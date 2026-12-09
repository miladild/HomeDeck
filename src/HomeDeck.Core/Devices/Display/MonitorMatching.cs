namespace HomeDeck.Core.Devices.Display;

/// <summary>
/// Finds the listed monitor that a saved device name and monitor id stand for. A name that is not listed
/// may be one of <see cref="MonitorInfo.OtherNames"/>. Other monitors can be driven from that source too, so
/// such a match is only a guess: it may turn a monitor on, but it must never turn one off.
/// </summary>
public static class MonitorMatching
{
    /// <summary>
    /// The monitor with <paramref name="monitorId"/>, otherwise the one called <paramref name="deviceName"/>.
    /// A name never stands in for an id that belongs to a different monitor model. Null when none fits.
    /// </summary>
    /// <param name="turningOn">Whether the match is used to turn a monitor on, which allows other names.</param>
    public static MonitorInfo? Find(
        IReadOnlyList<MonitorInfo> monitors, string deviceName, string? monitorId, bool turningOn)
    {
        ArgumentNullException.ThrowIfNull(monitors);

        if (monitors.FirstOrDefault(m => Same(m.MonitorId, monitorId)) is { } identified)
        {
            return identified;
        }

        var named = monitors.FirstOrDefault(m => Same(m.DeviceName, deviceName))
            ?? (turningOn
                ? monitors.FirstOrDefault(m => m.OtherNames.Contains(deviceName, StringComparer.OrdinalIgnoreCase))
                : null);

        // An id that is not listed means the monitor is unplugged, or Windows gave it a new id (another
        // port, a driver change). The model tells those apart well enough.
        var otherModel = monitorId is not null && named?.MonitorId is { } listedId && !Same(Model(listedId), Model(monitorId));
        return otherModel ? null : named;
    }

    /// <summary>
    /// The monitor a toggle of <paramref name="deviceName"/> acts on. Another name only finds a monitor that
    /// is off, because toggling one that is on would turn it off.
    /// </summary>
    public static MonitorInfo? FindForToggle(IReadOnlyList<MonitorInfo> monitors, string deviceName) =>
        Find(monitors, deviceName, null, turningOn: false)
        ?? (Find(monitors, deviceName, null, turningOn: true) is { IsAttached: false } off ? off : null);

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
            if (Find(monitors, entry.DeviceName, entry.MonitorId, turningOn: entry.IsEnabled) is { } monitor)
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
