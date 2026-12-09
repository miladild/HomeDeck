using HomeDeck.Core.Actions;

namespace HomeDeck.Core.Devices.Display;

/// <summary>
/// Applies a saved monitor layout through <see cref="IDisplayController"/>, which still enforces its own
/// safety rules (never the primary monitor, never the last attached one). Monitors that should come on
/// are turned on first, so turning one off never starts from a state where it is the last attached
/// display. A refused monitor is recorded and the rest of the layout still applies. Monitors that are
/// not present are skipped.
/// </summary>
public static class MonitorSetupApplier
{
    public static ActionResult Apply(IDisplayController displays, MonitorSetup setup)
    {
        ArgumentNullException.ThrowIfNull(displays);
        ArgumentNullException.ThrowIfNull(setup);

        var refusals = new List<string>();
        var wanted = MonitorMatching.Resolve(displays.ListMonitors(), setup.Entries);

        foreach (var (monitor, _) in wanted.Where(w => w.IsEnabled))
        {
            if (Current(displays, monitor, turningOn: true) is { IsAttached: false } off)
            {
                TryRun(() => displays.EnableMonitor(off.DeviceName), off.DeviceName, "turned on", refusals);
            }
        }

        foreach (var (monitor, _) in wanted.Where(w => !w.IsEnabled))
        {
            if (Current(displays, monitor, turningOn: false) is { IsAttached: true } on)
            {
                TryRun(() => displays.DisableMonitor(on.DeviceName), on.DeviceName, "turned off", refusals);
            }
        }

        return refusals.Count == 0
            ? ActionResult.Ok($"Applied setup '{setup.Name}'")
            : ActionResult.Fail(
                $"Applied setup '{setup.Name}', but some monitors were refused: {string.Join("; ", refusals)}");
    }

    /// <summary>
    /// The monitor as it is listed now. Each change can move a monitor that is off to another source name,
    /// so the list is read again before the next one.
    /// </summary>
    private static MonitorInfo? Current(IDisplayController displays, MonitorInfo monitor, bool turningOn) =>
        MonitorMatching.Find(displays.ListMonitors(), monitor.DeviceName, monitor.MonitorId, turningOn);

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
