using System.Collections.Concurrent;
using HomeDeck.Core.Devices.Display;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using HomeDeck.Platform.Windows.Internal;
using Microsoft.Extensions.Logging;

namespace HomeDeck.Platform.Windows.Display;

/// <summary>
/// Enable/disable monitors via the CCD API (<see cref="Win32Ccd.SetDisplayConfig"/>),
/// which is what Settings → Display uses on Windows 10/11. Listing monitors stays on
/// <c>EnumDisplayDevices</c> because it gives nice friendly names cheaply.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class DisplayController : IDisplayController
{
    // DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE: the mode entry that carries a source's desktop position.
    private const uint ModeInfoTypeSource = 1;

    // Guards against a driver that never ends its mode list; real lists run to a few hundred.
    private const int MaxEnumeratedModes = 10_000;

    // Serialises topology changes so two requests can't both pass the safety checks.
    private readonly object _topologyLock = new();
    private readonly ILogger<DisplayController> _logger;
    private readonly ConcurrentDictionary<string, Win32Display.DEVMODE> _lastKnownModes =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<DisplayTargetId, string> _lastActiveSources = new();
    private readonly IMonitorSetupStore? _setups;
    private readonly IMonitorAliasStore? _aliases;

    public DisplayController(
        ILogger<DisplayController> logger,
        IMonitorSetupStore? setups = null,
        IMonitorAliasStore? aliases = null)
    {
        _logger = logger;
        _setups = setups;
        _aliases = aliases;
    }

    /// <summary>
    /// Per-source metadata harvested from CCD: the Windows-style 1-based index, the
    /// EDID-derived monitor name, a connector kind ("HDMI", "USB", etc.), the monitor's device path and
    /// the other source names that stand for it.
    /// </summary>
    private sealed record CcdSourceInfo(
        int WindowsIndex,
        string? FriendlyName,
        string? ConnectorKind,
        string? MonitorId,
        IReadOnlyList<string> OtherNames);

    /// <summary>
    /// <see cref="Sources"/> has one source name per physical monitor. <see cref="HiddenNames"/> maps the
    /// other names of those monitors to the listed one.
    /// </summary>
    private sealed record CcdLayout(
        Dictionary<string, CcdSourceInfo> Sources,
        Dictionary<string, string> HiddenNames);

    public IReadOnlyList<MonitorInfo> ListMonitors() => ListMonitors(TryGetCcdLayout());

    /// <summary>
    /// Lists monitors for a change to <paramref name="deviceName"/>. A saved tile or setup may use a name
    /// that is no longer listed, so such a name is replaced with the one its monitor is listed under.
    /// </summary>
    private IReadOnlyList<MonitorInfo> ListMonitorsFor(ref string deviceName)
    {
        var layout = TryGetCcdLayout();
        if (layout is not null && layout.HiddenNames.TryGetValue(deviceName, out var listedName))
        {
            deviceName = listedName;
        }

        return ListMonitors(layout);
    }

    private IReadOnlyList<MonitorInfo> ListMonitors(CcdLayout? layout)
    {
        // "Real" = the OS has a CCD path for it. Phantoms (unconnected GPU outputs Windows still
        // remembers in the registry) don't get a path and would otherwise pollute the deck.
        // Critically, this also keeps a monitor in the list immediately after CCD-detach so it
        // stays toggleable; a width/registry-mode based filter loses the row right after disable.
        var ccdInfo = layout?.Sources;

        var results = new List<MonitorInfo>();
        var device = NewDisplayDevice();

        for (uint i = 0; Win32Display.EnumDisplayDevices(null, i, ref device, 0); i++)
        {
            if ((device.StateFlags & Win32Display.DISPLAY_DEVICE_MIRRORING_DRIVER) != 0)
            {
                device = NewDisplayDevice();
                continue;
            }

            // If we have CCD info, gate on it. If CCD failed for some reason, fall back to the
            // older "has a usable mode" probe so we still produce something sensible.
            CcdSourceInfo? ccd = null;
            if (ccdInfo is not null)
            {
                if (!ccdInfo.TryGetValue(device.DeviceName, out ccd))
                {
                    device = NewDisplayDevice();
                    continue;
                }
            }

            var attached = (device.StateFlags & Win32Display.DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) != 0;
            var primary = (device.StateFlags & Win32Display.DISPLAY_DEVICE_PRIMARY_DEVICE) != 0;

            // Keep a best-effort current-mode snapshot while the monitor is attached.
            // If Windows later drops registry mode data after detach, this lets us
            // re-enable it within the same host session.
            if (attached && TryGetCurrentDevMode(device.DeviceName, out var currentMode))
            {
                _lastKnownModes[device.DeviceName] = currentMode;
            }

            // Fall back gracefully if a freshly-detached monitor has no current mode yet —
            // we still want to list it so the user can re-enable it.
            TryGetMode(device.DeviceName, attached, out var width, out var height);
            if (ccdInfo is null && width == 0 && height == 0)
            {
                device = NewDisplayDevice();
                continue;
            }

            // Detached-but-non-reattachable outputs are just noise for the user. Keep only
            // monitors we can plausibly re-enable (cached mode, registry mode, or current mode).
            if (!attached && !CanAttemptAttach(device.DeviceName))
            {
                device = NewDisplayDevice();
                continue;
            }

            // Prefer CCD's monitor name (matches Settings → Display); fall back to
            // EnumDisplayDevices on the monitor child, then the GPU name.
            string friendly = ccd?.FriendlyName ?? device.DeviceString;
            if (string.IsNullOrWhiteSpace(friendly))
            {
                var monitor = NewDisplayDevice();
                if (Win32Display.EnumDisplayDevices(device.DeviceName, 0, ref monitor, 0)
                    && !string.IsNullOrWhiteSpace(monitor.DeviceString))
                {
                    friendly = monitor.DeviceString;
                }
            }

            // Fallback Windows index = position in enumeration order (1-based) if CCD didn't
            // give us one. In practice CCD always wins because we gate on it above.
            var index = ccd?.WindowsIndex ?? results.Count + 1;

            results.Add(new MonitorInfo(
                DeviceName: device.DeviceName,
                FriendlyName: friendly,
                IsAttached: attached,
                IsPrimary: primary,
                Width: width,
                Height: height,
                WindowsIndex: index,
                ConnectorKind: ccd?.ConnectorKind)
            {
                MonitorId = ccd?.MonitorId,
                OtherNames = ccd?.OtherNames ?? [],
            });

            device = NewDisplayDevice();
        }

        return results;
    }

    /// <summary>
    /// Reads the CCD paths and keeps one <c>\\.\DISPLAYn</c> source name per physical monitor. Includes
    /// only paths whose target is physically connected (active path, or inactive but the monitor is
    /// still plugged in). The Windows-style index follows the order in which monitors first appear in
    /// the path array ("1, 2, 3, …"). Returns <c>null</c> if the CCD query fails so the caller can
    /// fall back.
    /// </summary>
    private CcdLayout? TryGetCcdLayout()
    {
        try
        {
            var (paths, _) = QueryAllPaths();
            var candidates = new List<DisplayPath>();
            var adapters = new Dictionary<DisplayTargetId, Win32Ccd.LUID>();
            foreach (var p in paths)
            {
                var isActive = (p.flags & Win32Ccd.DISPLAYCONFIG_PATH_ACTIVE) != 0;
                if (!isActive && !p.targetInfo.targetAvailable)
                    continue;

                var sourceName = TryGetSourceGdiName(p.sourceInfo.adapterId, p.sourceInfo.id);
                if (string.IsNullOrWhiteSpace(sourceName))
                    continue;

                var adapter = p.targetInfo.adapterId;
                var target = new DisplayTargetId(((long)adapter.HighPart << 32) | adapter.LowPart, p.targetInfo.id);
                adapters[target] = adapter;
                candidates.Add(new DisplayPath(target, sourceName, isActive));
                if (isActive)
                {
                    _lastActiveSources[target] = sourceName;
                }
            }

            var sources = new Dictionary<string, CcdSourceInfo>(StringComparer.OrdinalIgnoreCase);
            var hiddenNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var monitor in MonitorPathGrouping.Group(candidates, CanAttemptAttach, ReadSourcePreferences()))
            {
                var (friendly, connector, devicePath) = TryGetTargetDetails(adapters[monitor.Target], monitor.Target.TargetId);
                sources[monitor.DeviceName] = new CcdSourceInfo(
                    monitor.WindowsIndex, friendly, connector, devicePath, monitor.HiddenNames);
                foreach (var hidden in monitor.HiddenNames)
                {
                    hiddenNames[hidden] = monitor.DeviceName;
                }
            }
            return sources.Count > 0 ? new CcdLayout(sources, hiddenNames) : null;
        }
        catch
        {
            return null;
        }
    }

    private SourcePreferences ReadSourcePreferences()
    {
        var turnedOn = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var aliased = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            turnedOn.UnionWith(_setups?.GetAll().SelectMany(s => s.Entries).Where(e => e.IsEnabled).Select(e => e.DeviceName) ?? []);
            aliased.UnionWith(_aliases?.GetAllAliases().Keys ?? []);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Preferences only decide which name a monitor is listed under, so listing carries on without them.
            _logger.LogDebug(ex, "Could not read saved monitor setups");
        }

        return new SourcePreferences(turnedOn, _lastActiveSources, aliased);
    }

    private static (string? FriendlyName, string? ConnectorKind, string? DevicePath) TryGetTargetDetails(
        Win32Ccd.LUID adapterId, uint targetId)
    {
        var packet = new Win32Ccd.DISPLAYCONFIG_TARGET_DEVICE_NAME
        {
            header = new Win32Ccd.DISPLAYCONFIG_DEVICE_INFO_HEADER
            {
                type = Win32Ccd.DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME,
                size = (uint)Marshal.SizeOf<Win32Ccd.DISPLAYCONFIG_TARGET_DEVICE_NAME>(),
                adapterId = adapterId,
                id = targetId,
            },
            monitorFriendlyDeviceName = string.Empty,
            monitorDevicePath = string.Empty,
        };

        if (Win32Ccd.DisplayConfigGetDeviceInfo(ref packet) != Win32Ccd.ERROR_SUCCESS)
        {
            return (null, null, null);
        }

        var friendly = string.IsNullOrWhiteSpace(packet.monitorFriendlyDeviceName) ? null : packet.monitorFriendlyDeviceName;
        var devicePath = string.IsNullOrWhiteSpace(packet.monitorDevicePath) ? null : packet.monitorDevicePath;
        return (friendly, OutputTechnologyName(packet.outputTechnology), devicePath);
    }

    private static string? OutputTechnologyName(uint tech) => tech switch
    {
        Win32Ccd.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_HD15 => "VGA",
        Win32Ccd.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_DVI => "DVI",
        Win32Ccd.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_HDMI => "HDMI",
        Win32Ccd.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_LVDS => "LVDS",
        Win32Ccd.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_DISPLAYPORT_EXTERNAL => "DisplayPort",
        Win32Ccd.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_DISPLAYPORT_EMBEDDED => "eDP",
        Win32Ccd.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_UDI_EXTERNAL => "USB-C",
        Win32Ccd.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_UDI_EMBEDDED => "USB-C",
        Win32Ccd.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_MIRACAST => "Miracast",
        Win32Ccd.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INDIRECT_WIRED => "USB",
        Win32Ccd.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INDIRECT_VIRTUAL => "Virtual",
        Win32Ccd.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INTERNAL => "Internal",
        _ => null,
    };

    public void DisableMonitor(string deviceName)
    {
        ArgumentException.ThrowIfNullOrEmpty(deviceName);

        lock (_topologyLock)
        {
            DisableMonitorCore(deviceName);
        }
    }

    private void DisableMonitorCore(string deviceName)
    {
        var monitors = ListMonitorsFor(ref deviceName);
        var target = monitors.FirstOrDefault(m => string.Equals(m.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Monitor not found: {deviceName}");

        if (!target.IsAttached)
        {
            _logger.LogInformation("Monitor {DeviceName} is already disabled; nothing to do", deviceName);
            return;
        }
        if (target.IsPrimary)
        {
            throw new InvalidOperationException(
                $"Refusing to disable the primary monitor ({deviceName}). Set a different monitor as primary first.");
        }
        if (monitors.Count(m => m.IsAttached) <= 1)
        {
            throw new InvalidOperationException(
                $"Refusing to disable {deviceName}: it is the only attached monitor.");
        }

        _logger.LogInformation("Disabling monitor {DeviceName}", deviceName);
        if (TryGetCurrentDevMode(deviceName, out var modeBeforeDetach))
        {
            _lastKnownModes[deviceName] = modeBeforeDetach;
        }
        DetachWithCcd(deviceName);
    }

    public void EnableMonitor(string deviceName)
    {
        ArgumentException.ThrowIfNullOrEmpty(deviceName);

        lock (_topologyLock)
        {
            EnableMonitorCore(deviceName);
        }
    }

    private void EnableMonitorCore(string deviceName)
    {
        var monitors = ListMonitorsFor(ref deviceName);
        var target = monitors.FirstOrDefault(m => string.Equals(m.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase));
        if (target?.IsAttached == true)
        {
            _logger.LogInformation("Monitor {DeviceName} is already enabled; nothing to do", deviceName);
            return;
        }

        _logger.LogInformation("Enabling monitor {DeviceName}", deviceName);

        _lastKnownModes.TryGetValue(deviceName, out var cachedMode);
        AttachWithChangeDisplaySettings(deviceName, cachedMode);
        ApplyRecommendedResolutionForDevice(deviceName);
    }

    private bool CanAttemptAttach(string deviceName)
    {
        _lastKnownModes.TryGetValue(deviceName, out var cachedMode);
        return TryLoadDevModeForAttach(deviceName, cachedMode, out _, out _);
    }

    public bool ToggleMonitor(string deviceName)
    {
        lock (_topologyLock)
        {
            var monitors = ListMonitorsFor(ref deviceName);
            var target = monitors.FirstOrDefault(m => string.Equals(m.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"Monitor not found: {deviceName}");

            if (target.IsAttached)
            {
                DisableMonitor(deviceName);
                return false;
            }
            EnableMonitor(deviceName);
            return true;
        }
    }

    /// <summary>
    /// Detaches a monitor by clearing the <see cref="Win32Ccd.DISPLAYCONFIG_PATH_ACTIVE"/>
    /// flag on its CCD path. CCD is the modern API Settings → Display uses for detach,
    /// and is the only one that reliably handles refusal-by-driver edge cases like the
    /// last attached display or layout-locked configurations.
    /// </summary>
    private static void DetachWithCcd(string deviceName)
    {
        var (paths, modes) = QueryAllPaths();

        // The safety rules are checked against this exact snapshot, which is what gets applied.
        EnsureSafeToDetach(deviceName, paths, modes, out var matched, out var active);

        for (var i = 0; i < paths.Length; i++)
        {
            var sourceName = TryGetSourceGdiName(paths[i].sourceInfo.adapterId, paths[i].sourceInfo.id);
            if (!string.Equals(sourceName, deviceName, StringComparison.OrdinalIgnoreCase))
                continue;

            paths[i].flags &= ~Win32Ccd.DISPLAYCONFIG_PATH_ACTIVE;
        }

        if (!matched)
        {
            throw new InvalidOperationException(
                $"No CCD path matched {deviceName}. The OS doesn't recognize this monitor source.");
        }
        if (!active)
        {
            return; // Detached since the caller looked; nothing to apply.
        }

        var flags = Win32Ccd.SDC_APPLY | Win32Ccd.SDC_USE_SUPPLIED_DISPLAY_CONFIG
                  | Win32Ccd.SDC_SAVE_TO_DATABASE | Win32Ccd.SDC_ALLOW_CHANGES;

        var rc = Win32Ccd.SetDisplayConfig((uint)paths.Length, paths, (uint)modes.Length, modes, flags);
        if (rc != Win32Ccd.ERROR_SUCCESS)
        {
            throw new InvalidOperationException(
                $"SetDisplayConfig failed with Win32 error {rc} ({DescribeWin32(rc)}).");
        }
    }

    /// <summary>
    /// Throws if detaching <paramref name="deviceName"/> would disable the primary monitor
    /// or leave no other active display. Fails closed when primary status can't be verified.
    /// </summary>
    private static void EnsureSafeToDetach(
        string deviceName,
        Win32Ccd.DISPLAYCONFIG_PATH_INFO[] paths,
        Win32Ccd.DISPLAYCONFIG_MODE_INFO[] modes,
        out bool matched,
        out bool active)
    {
        matched = false;
        active = false;
        var otherActive = false;

        foreach (var path in paths)
        {
            var sourceName = TryGetSourceGdiName(path.sourceInfo.adapterId, path.sourceInfo.id);
            var isActive = (path.flags & Win32Ccd.DISPLAYCONFIG_PATH_ACTIVE) != 0;

            if (!string.Equals(sourceName, deviceName, StringComparison.OrdinalIgnoreCase))
            {
                otherActive |= isActive && path.targetInfo.targetAvailable && !string.IsNullOrWhiteSpace(sourceName);
                continue;
            }

            matched = true;
            if (!isActive)
                continue;

            active = true;
            var index = path.sourceInfo.modeInfoIdx;
            if (index >= (uint)modes.Length || modes[index].infoType != ModeInfoTypeSource)
            {
                throw new InvalidOperationException(
                    $"Can't confirm that {deviceName} is not the primary monitor, so it was left on. Try again.");
            }

            // DISPLAYCONFIG_SOURCE_MODE.position: x is at byte 12 of the union, y at byte 16.
            var x = (int)(modes[index]._payload1 >> 32);
            var y = unchecked((int)modes[index]._payload2);
            if (x == 0 && y == 0)
            {
                throw PrimaryMonitorRefusal(deviceName);
            }
        }

        if (!active)
            return;

        if (IsGdiPrimary(deviceName))
        {
            throw PrimaryMonitorRefusal(deviceName);
        }
        if (!otherActive)
        {
            throw new InvalidOperationException(
                $"Refusing to disable {deviceName}: it is the only attached monitor.");
        }
    }

    private static InvalidOperationException PrimaryMonitorRefusal(string deviceName) =>
        new($"Refusing to disable the primary monitor ({deviceName}). Set a different monitor as primary first.");

    private static bool IsGdiPrimary(string deviceName)
    {
        var device = NewDisplayDevice();
        for (uint i = 0; Win32Display.EnumDisplayDevices(null, i, ref device, 0); i++)
        {
            if (string.Equals(device.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase))
            {
                return (device.StateFlags & Win32Display.DISPLAY_DEVICE_PRIMARY_DEVICE) != 0;
            }
            device = NewDisplayDevice();
        }
        return false;
    }

    private static (Win32Ccd.DISPLAYCONFIG_PATH_INFO[] paths, Win32Ccd.DISPLAYCONFIG_MODE_INFO[] modes) QueryAllPaths()
        => QueryPaths(Win32Ccd.QDC_ALL_PATHS);

    private static (Win32Ccd.DISPLAYCONFIG_PATH_INFO[] paths, Win32Ccd.DISPLAYCONFIG_MODE_INFO[] modes) QueryPaths(uint queryFlags)
    {
        var rc = Win32Ccd.GetDisplayConfigBufferSizes(queryFlags, out var pathCount, out var modeCount);
        if (rc != Win32Ccd.ERROR_SUCCESS)
        {
            throw new InvalidOperationException(
                $"GetDisplayConfigBufferSizes failed with Win32 error {rc} ({DescribeWin32(rc)}).");
        }

        var paths = new Win32Ccd.DISPLAYCONFIG_PATH_INFO[pathCount];
        var modes = new Win32Ccd.DISPLAYCONFIG_MODE_INFO[modeCount];

        rc = Win32Ccd.QueryDisplayConfig(queryFlags, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero);
        if (rc != Win32Ccd.ERROR_SUCCESS)
        {
            throw new InvalidOperationException(
                $"QueryDisplayConfig failed with Win32 error {rc} ({DescribeWin32(rc)}).");
        }

        // Trim to actual element counts in case the OS returned a smaller subset than the buffer.
        if (pathCount != paths.Length) Array.Resize(ref paths, (int)pathCount);
        if (modeCount != modes.Length) Array.Resize(ref modes, (int)modeCount);

        return (paths, modes);
    }

    private static string? TryGetSourceGdiName(Win32Ccd.LUID adapterId, uint sourceId)
    {
        var packet = new Win32Ccd.DISPLAYCONFIG_SOURCE_DEVICE_NAME
        {
            header = new Win32Ccd.DISPLAYCONFIG_DEVICE_INFO_HEADER
            {
                type = Win32Ccd.DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME,
                size = (uint)Marshal.SizeOf<Win32Ccd.DISPLAYCONFIG_SOURCE_DEVICE_NAME>(),
                adapterId = adapterId,
                id = sourceId,
            },
            viewGdiDeviceName = string.Empty,
        };

        return Win32Ccd.DisplayConfigGetDeviceInfo(ref packet) == Win32Ccd.ERROR_SUCCESS
            ? packet.viewGdiDeviceName
            : null;
    }

    private static bool TryGetMode(string deviceName, bool isAttached, out int width, out int height)
    {
        var dm = NewDevMode();
        var modeIndex = isAttached ? Win32Display.ENUM_CURRENT_SETTINGS : Win32Display.ENUM_REGISTRY_SETTINGS;
        if (Win32Display.EnumDisplaySettings(deviceName, modeIndex, ref dm)
            && dm.dmPelsWidth > 0 && dm.dmPelsHeight > 0)
        {
            width = dm.dmPelsWidth;
            height = dm.dmPelsHeight;
            return true;
        }

        dm = NewDevMode();
        var fallback = isAttached ? Win32Display.ENUM_REGISTRY_SETTINGS : Win32Display.ENUM_CURRENT_SETTINGS;
        if (Win32Display.EnumDisplaySettings(deviceName, fallback, ref dm)
            && dm.dmPelsWidth > 0 && dm.dmPelsHeight > 0)
        {
            width = dm.dmPelsWidth;
            height = dm.dmPelsHeight;
            return true;
        }

        width = 0;
        height = 0;
        return false;
    }

    private static bool TryGetCurrentDevMode(string deviceName, out Win32Display.DEVMODE dm)
    {
        dm = NewDevMode();
        return Win32Display.EnumDisplaySettings(deviceName, Win32Display.ENUM_CURRENT_SETTINGS, ref dm)
            && dm.dmPelsWidth > 0 && dm.dmPelsHeight > 0;
    }

    /// <summary>
    /// Applies the driver's largest enumerated mode at this resolution ("recommended"),
    /// matching Settings → Display picking native timing after extend.
    /// </summary>
    private void ApplyRecommendedResolutionForDevice(string deviceName)
    {
        if (!TryGetBestEnumeratedDevMode(deviceName, out var best))
            return;

        // Enumerated modes carry no position; staging one would move the monitor to (0,0).
        if (!TryStageAttach(deviceName, ref best, out var stageCode, includePosition: false))
        {
            _logger.LogDebug(
                "Recommended resolution staging failed for {DeviceName}: {Result}", deviceName, DescribeDispChange(stageCode));
            return;
        }

        var apply = Win32Display.ChangeDisplaySettingsEx(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
        if (apply != Win32Display.DISP_CHANGE_SUCCESSFUL)
        {
            _logger.LogDebug("Apply after recommended mode for {DeviceName} failed: {Result}", deviceName, DescribeDispChange(apply));
        }
    }

    /// <summary>
    /// Re-attaches a previously detached monitor with the classic
    /// <see cref="Win32Display.ChangeDisplaySettingsEx"/> two-step pattern: stage the
    /// saved DEVMODE to the registry with <c>CDS_NORESET</c>, then commit all staged
    /// changes with a null-device apply call. This avoids the modeInfoIdx-invalid
    /// problem that breaks CCD-based enable.
    /// </summary>
    private void AttachWithChangeDisplaySettings(string deviceName, Win32Display.DEVMODE cachedMode)
    {
        if (!TryLoadDevModeForAttach(deviceName, cachedMode, out var dm, out var fromModeList))
        {
            throw new InvalidOperationException(
                $"No saved mode for {deviceName}; Windows has nothing to re-attach with. " +
                "Enable the monitor once via Settings → Display so the OS records a mode.");
        }
        if (fromModeList)
        {
            PlaceRightOfDesktop(ref dm);
        }

        // Retry with progressively looser field sets. Many drivers reject stale
        // frequency/BPP or position after detach (BADMODE) but accept width/height-only.
        var staged = TryStageAttach(deviceName, ref dm, out var stageCode);

        // If the cached/registry mode is stale, try a driver-advertised mode from the
        // mode list (what Windows Settings effectively does when you choose Extend).
        if (!staged && TryGetBestEnumeratedDevMode(deviceName, out var enumerated))
        {
            PlaceRightOfDesktop(ref enumerated);
            staged = TryStageAttach(deviceName, ref enumerated, out stageCode);
        }
        if (!staged)
        {
            throw new InvalidOperationException(
                $"Failed to stage attach for {deviceName}: {DescribeDispChange(stageCode)}.");
        }

        // Apply all staged changes.
        var apply = Win32Display.ChangeDisplaySettingsEx(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
        if (apply != Win32Display.DISP_CHANGE_SUCCESSFUL)
        {
            throw new InvalidOperationException(
                $"Failed to apply attach for {deviceName}: {DescribeDispChange(apply)}.");
        }
    }

    /// <summary>
    /// Modes from the driver's list carry no position, which would stage the monitor at (0,0), on top of
    /// the primary one.
    /// </summary>
    private static void PlaceRightOfDesktop(ref Win32Display.DEVMODE dm)
    {
        var attached = new List<DesktopArea>();
        var device = NewDisplayDevice();
        for (uint i = 0; Win32Display.EnumDisplayDevices(null, i, ref device, 0); i++)
        {
            if ((device.StateFlags & Win32Display.DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) != 0
                && (device.StateFlags & Win32Display.DISPLAY_DEVICE_MIRRORING_DRIVER) == 0
                && TryGetCurrentDevMode(device.DeviceName, out var mode))
            {
                attached.Add(new DesktopArea(mode.dmPositionX, mode.dmPositionY, mode.dmPelsWidth, mode.dmPelsHeight));
            }
            device = NewDisplayDevice();
        }

        (dm.dmPositionX, dm.dmPositionY) = DisplayPlacement.RightOfDesktop(attached);
    }

    private static bool TryStageAttach(
        string deviceName, ref Win32Display.DEVMODE dm, out int stageCode, bool includePosition = true)
    {
        var position = includePosition ? Win32Display.DM_POSITION : 0u;

        // Full fidelity attempt.
        stageCode = StageWithFields(deviceName, ref dm,
            position | Win32Display.DM_PELSWIDTH | Win32Display.DM_PELSHEIGHT
          | Win32Display.DM_BITSPERPEL | Win32Display.DM_DISPLAYFREQUENCY);
        if (stageCode == Win32Display.DISP_CHANGE_SUCCESSFUL) return true;

        // Drop frequency/BPP.
        stageCode = StageWithFields(deviceName, ref dm,
            position | Win32Display.DM_PELSWIDTH | Win32Display.DM_PELSHEIGHT);
        if (stageCode == Win32Display.DISP_CHANGE_SUCCESSFUL) return true;

        // Last chance: geometry only (let Windows pick position).
        stageCode = StageWithFields(deviceName, ref dm,
            Win32Display.DM_PELSWIDTH | Win32Display.DM_PELSHEIGHT);
        return stageCode == Win32Display.DISP_CHANGE_SUCCESSFUL;
    }

    private static int StageWithFields(string deviceName, ref Win32Display.DEVMODE dm, uint fields)
    {
        dm.dmFields = fields;
        return Win32Display.ChangeDisplaySettingsEx(deviceName, ref dm, IntPtr.Zero,
            Win32Display.CDS_UPDATEREGISTRY | Win32Display.CDS_NORESET, IntPtr.Zero);
    }

    /// <summary>
    /// Loads the most useful DEVMODE we can find for re-attach: registry first (Windows'
    /// last-known-good for this monitor), then current settings as a fallback. Requires
    /// non-zero pixel dimensions; without them ChangeDisplaySettingsEx will reject.
    /// <paramref name="fromModeList"/> says the mode is from the driver's list and so has no position.
    /// </summary>
    private static bool TryLoadDevModeForAttach(
        string deviceName, Win32Display.DEVMODE preferred, out Win32Display.DEVMODE dm, out bool fromModeList)
    {
        fromModeList = false;
        if (preferred.dmPelsWidth > 0 && preferred.dmPelsHeight > 0)
        {
            dm = preferred;
            return true;
        }

        dm = NewDevMode();
        if (Win32Display.EnumDisplaySettings(deviceName, Win32Display.ENUM_REGISTRY_SETTINGS, ref dm)
            && dm.dmPelsWidth > 0 && dm.dmPelsHeight > 0)
        {
            return true;
        }

        dm = NewDevMode();
        if (Win32Display.EnumDisplaySettings(deviceName, Win32Display.ENUM_CURRENT_SETTINGS, ref dm)
            && dm.dmPelsWidth > 0 && dm.dmPelsHeight > 0)
        {
            return true;
        }

        fromModeList = true;
        return TryGetBestEnumeratedDevMode(deviceName, out dm);
    }

    /// <summary>
    /// Enumerates all advertised modes for <paramref name="deviceName"/> and selects the
    /// native-like choice (maximum pixel area, then refresh), aligned with Settings → Display.
    /// </summary>
    private static bool TryGetBestEnumeratedDevMode(string deviceName, out Win32Display.DEVMODE dm)
    {
        var candidates = new List<ModeCandidate>();
        var snapshots = new List<Win32Display.DEVMODE>();

        for (var i = 0; i < MaxEnumeratedModes; i++)
        {
            var d = NewDevMode();
            if (!Win32Display.EnumDisplaySettings(deviceName, i, ref d))
                break;
            if (d.dmPelsWidth <= 0 || d.dmPelsHeight <= 0)
                continue;
            candidates.Add(new ModeCandidate(d.dmPelsWidth, d.dmPelsHeight, d.dmDisplayFrequency));
            snapshots.Add(d);
        }

        dm = default;
        if (candidates.Count == 0)
            return false;

        var idx = DisplayModeSelection.SelectBestModeIndex(candidates);
        if (idx < 0 || idx >= snapshots.Count)
            return false;

        dm = snapshots[idx];
        return true;
    }

    private static Win32Display.DISPLAY_DEVICE NewDisplayDevice() =>
        new() { cb = Marshal.SizeOf<Win32Display.DISPLAY_DEVICE>() };

    private static Win32Display.DEVMODE NewDevMode() =>
        new() { dmSize = (short)Marshal.SizeOf<Win32Display.DEVMODE>() };

    private static string DescribeDispChange(int code) => code switch
    {
        0 => "DISP_CHANGE_SUCCESSFUL",
        1 => "DISP_CHANGE_RESTART (needs reboot)",
        -1 => "DISP_CHANGE_FAILED",
        -2 => "DISP_CHANGE_BADMODE",
        -3 => "DISP_CHANGE_NOTUPDATED",
        -4 => "DISP_CHANGE_BADFLAGS",
        -5 => "DISP_CHANGE_BADPARAM",
        -6 => "DISP_CHANGE_BADDUALVIEW",
        _ => $"code {code}",
    };

    private static string DescribeWin32(int code) => code switch
    {
        0 => "ERROR_SUCCESS",
        5 => "ERROR_ACCESS_DENIED",
        87 => "ERROR_INVALID_PARAMETER",
        122 => "ERROR_INSUFFICIENT_BUFFER",
        1168 => "ERROR_NOT_FOUND",
        1359 => "ERROR_INTERNAL_ERROR",
        _ => $"code {code}",
    };
}
