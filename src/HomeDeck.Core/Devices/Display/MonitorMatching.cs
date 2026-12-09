namespace HomeDeck.Core.Devices.Display;

/// <summary>
/// Finds the listed monitor that a saved device name and monitor id stand for. One physical monitor can
/// appear under several source names, so a name may be one of <see cref="MonitorInfo.OtherNames"/>.
/// </summary>
public static class MonitorMatching
{
    /// <summary>
    /// The monitor with <paramref name="monitorId"/>, otherwise the one called <paramref name="deviceName"/>.
    /// A name never stands in for an id that belongs to a different monitor model. Null when none fits.
    /// </summary>
    public static MonitorInfo? Find(IReadOnlyList<MonitorInfo> monitors, string deviceName, string? monitorId)
    {
        ArgumentNullException.ThrowIfNull(monitors);

        if (monitors.FirstOrDefault(m => Same(m.MonitorId, monitorId)) is { } identified)
        {
            return identified;
        }

        var named = monitors.FirstOrDefault(m => Same(m.DeviceName, deviceName))
            ?? monitors.FirstOrDefault(m => m.OtherNames.Contains(deviceName, StringComparer.OrdinalIgnoreCase));

        // An id that is not listed means the monitor is unplugged, or Windows gave it a new id (another
        // port, a driver change). The model tells those apart well enough.
        var otherModel = monitorId is not null && named?.MonitorId is { } listedId && !Same(Model(listedId), Model(monitorId));
        return otherModel ? null : named;
    }

    /// <summary>
    /// What a setup asks of each listed monitor it mentions, in the order the setup first mentions them.
    /// Entries that disagree about one monitor leave it on. An entry that only matches by name, although it
    /// has an id, gives way to an entry that has that monitor's id.
    /// </summary>
    public static IReadOnlyList<(MonitorInfo Monitor, bool IsEnabled)> Resolve(
        IReadOnlyList<MonitorInfo> monitors,
        IReadOnlyList<MonitorSetupEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(monitors);
        ArgumentNullException.ThrowIfNull(entries);

        var matches = new List<(MonitorSetupEntry Entry, MonitorInfo Monitor)>();
        foreach (var entry in entries)
        {
            if (Find(monitors, entry.DeviceName, entry.MonitorId) is { } monitor)
            {
                matches.Add((entry, monitor));
            }
        }

        var identified = matches
            .Where(m => Same(m.Entry.MonitorId, m.Monitor.MonitorId))
            .Select(m => m.Monitor)
            .ToHashSet();

        return matches
            .Where(m => m.Entry.MonitorId is null
                || Same(m.Entry.MonitorId, m.Monitor.MonitorId)
                || !identified.Contains(m.Monitor))
            .GroupBy(m => m.Monitor)
            .Select(g => (g.Key, g.Any(m => m.Entry.IsEnabled)))
            .ToArray();
    }

    private static bool Same(string? left, string? right) =>
        left is not null && string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    /// <summary>The model part of a monitor device path, <c>\\?\DISPLAY#model#instance#class</c>.</summary>
    private static string Model(string monitorId)
    {
        var parts = monitorId.Split('#');
        return parts.Length > 1 ? parts[1] : monitorId;
    }
}
