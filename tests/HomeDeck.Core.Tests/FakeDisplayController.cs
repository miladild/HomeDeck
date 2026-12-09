using HomeDeck.Core.Devices.Display;

namespace HomeDeck.Core.Tests;

/// <summary>
/// In-memory display controller for tests. It applies the same guards as the Windows controller
/// (never the primary monitor, never the last attached monitor) and records every enable and disable,
/// so tests can check ordering and refusals without touching a real display.
/// </summary>
public sealed class FakeDisplayController : IDisplayController
{
    private readonly List<MonitorInfo> _monitors;

    public FakeDisplayController(params MonitorInfo[] monitors)
    {
        _monitors = [.. monitors];
    }

    /// <summary>Enable and disable calls in the order they were made, for example "enable:DISPLAY2".</summary>
    public List<string> Calls { get; } = [];

    /// <summary>Lets a test change the list after a monitor is turned on, as Windows may when sources move.</summary>
    public Action<List<MonitorInfo>>? AfterEnable { get; set; }

    public IReadOnlyList<MonitorInfo> ListMonitors() => _monitors.ToArray();

    public void EnableMonitor(string deviceName)
    {
        Calls.Add($"enable:{deviceName}");
        var index = IndexOf(deviceName);
        _monitors[index] = _monitors[index] with { IsAttached = true };
        AfterEnable?.Invoke(_monitors);
    }

    public void DisableMonitor(string deviceName)
    {
        Calls.Add($"disable:{deviceName}");
        var index = IndexOf(deviceName);
        var target = _monitors[index];
        if (!target.IsAttached)
        {
            return;
        }

        if (target.IsPrimary)
        {
            throw new InvalidOperationException(
                $"Refusing to disable the primary monitor ({deviceName}). Set a different monitor as primary first.");
        }

        if (_monitors.Count(m => m.IsAttached) <= 1)
        {
            throw new InvalidOperationException($"Refusing to disable {deviceName}: it is the only attached monitor.");
        }

        _monitors[index] = target with { IsAttached = false };
    }

    public bool ToggleMonitor(string deviceName)
    {
        if (_monitors[IndexOf(deviceName)].IsAttached)
        {
            DisableMonitor(deviceName);
            return false;
        }

        EnableMonitor(deviceName);
        return true;
    }

    public bool IsAttached(string deviceName) => _monitors[IndexOf(deviceName)].IsAttached;

    private int IndexOf(string deviceName)
    {
        var index = _monitors.FindIndex(m => string.Equals(m.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase));
        return index >= 0 ? index : throw new InvalidOperationException($"Monitor not found: {deviceName}");
    }
}
