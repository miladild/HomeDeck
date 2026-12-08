using HomeDeck.Core.Actions;

namespace HomeDeck.Core.Devices.Display;

/// <summary>
/// Applies a saved monitor layout through <see cref="IDisplayController"/>, which still enforces its own
/// safety rules (never the primary monitor, never the last attached one). Monitors that should come on
/// are turned on first, so turning one off never starts from a state where it is the last attached
/// display. A refused monitor is recorded and the rest of the layout still applies.
/// </summary>
public static class MonitorSetupApplier
{
    public static ActionResult Apply(IDisplayController displays, MonitorSetup setup)
    {
        ArgumentNullException.ThrowIfNull(displays);
        ArgumentNullException.ThrowIfNull(setup);

        var refusals = new List<string>();

        var attached = AttachedState(displays);
        foreach (var entry in setup.Entries.Where(e => e.IsEnabled))
        {
            if (attached.TryGetValue(entry.DeviceName, out var isOn) && !isOn)
            {
                TryRun(() => displays.EnableMonitor(entry.DeviceName), entry.DeviceName, "turned on", refusals);
            }
        }

        attached = AttachedState(displays);
        foreach (var entry in setup.Entries.Where(e => !e.IsEnabled))
        {
            if (attached.TryGetValue(entry.DeviceName, out var isOn) && isOn)
            {
                TryRun(() => displays.DisableMonitor(entry.DeviceName), entry.DeviceName, "turned off", refusals);
            }
        }

        return refusals.Count == 0
            ? ActionResult.Ok($"Applied setup '{setup.Name}'")
            : ActionResult.Fail(
                $"Applied setup '{setup.Name}', but some monitors were refused: {string.Join("; ", refusals)}");
    }

    /// <summary>Monitors that are present, keyed by device name. Monitors missing from the list are skipped, as before.</summary>
    private static Dictionary<string, bool> AttachedState(IDisplayController displays)
    {
        var state = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (var monitor in displays.ListMonitors())
        {
            state[monitor.DeviceName] = monitor.IsAttached;
        }

        return state;
    }

    private static void TryRun(Action change, string deviceName, string outcome, List<string> refusals)
    {
        try
        {
            change();
        }
        catch (Exception ex)
        {
            refusals.Add($"{deviceName} could not be {outcome}: {ex.Message}");
        }
    }
}
