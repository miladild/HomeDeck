using System.Globalization;

namespace HomeDeck.Core.Devices.Display;

/// <summary>One physical output on one graphics adapter, which is where a monitor is plugged in.</summary>
public readonly record struct DisplayTargetId(long AdapterId, uint TargetId);

/// <summary>
/// A way Windows could drive <see cref="Target"/> from the source <see cref="SourceName"/>. Only active paths
/// and paths whose monitor is connected belong here.
/// </summary>
public readonly record struct DisplayPath(DisplayTargetId Target, string SourceName, bool IsActive);

/// <summary>
/// A monitor with the one source name it is listed under. <see cref="HiddenNames"/> are unlisted source names
/// that could drive it, see <see cref="MonitorInfo.OtherNames"/>.
/// </summary>
public sealed record PhysicalMonitor(
    DisplayTargetId Target,
    string DeviceName,
    int WindowsIndex,
    IReadOnlyList<string> HiddenNames);

/// <summary>
/// What favours one source name over another for a monitor that is off, strongest first. Saved setups and
/// aliases are keyed by source name, so keeping a name they mention is what keeps them working.
/// </summary>
public sealed record SourcePreferences(
    IReadOnlySet<string> TurnedOnBySetups,
    IReadOnlyDictionary<DisplayTargetId, string> LastActive,
    IReadOnlySet<string> Aliased)
{
    public static SourcePreferences None { get; } =
        new(new HashSet<string>(), new Dictionary<DisplayTargetId, string>(), new HashSet<string>());
}

/// <summary>
/// Turns the paths Windows reports into one entry per physical monitor. Windows reports a path for every
/// source that could drive a monitor, so a monitor that is off appears under several source names.
/// </summary>
public static class MonitorPathGrouping
{
    /// <param name="paths">In the order Windows returned them, which sets the monitor numbering.</param>
    /// <param name="canAttach">Whether a monitor that is off could be turned on through this source.</param>
    public static IReadOnlyList<PhysicalMonitor> Group(
        IReadOnlyList<DisplayPath> paths,
        Func<string, bool> canAttach,
        SourcePreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(canAttach);
        ArgumentNullException.ThrowIfNull(preferences);

        var attachable = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        bool CanAttach(string source) =>
            attachable.TryGetValue(source, out var known) ? known : attachable[source] = canAttach(source);

        var kept = new Dictionary<DisplayTargetId, string>();
        var usedSources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // An active path says which source a monitor is on. Cloned monitors share a source and stay one
        // entry, because turning that source off turns off all of them.
        var activeTargets = new HashSet<DisplayTargetId>();
        foreach (var path in paths.Where(p => p.IsActive))
        {
            activeTargets.Add(path.Target);
            if (usedSources.Add(path.SourceName))
            {
                kept[path.Target] = path.SourceName;
            }
        }

        // A monitor that is off gets a source no other entry uses.
        var targets = paths.Select(p => p.Target).Distinct().ToArray();
        foreach (var target in targets.Where(t => !activeTargets.Contains(t)))
        {
            preferences.LastActive.TryGetValue(target, out var lastActive);
            var source = paths
                .Where(p => p.Target == target)
                .Select(p => p.SourceName)
                .Where(s => !usedSources.Contains(s) && CanAttach(s))
                .OrderByDescending(s => Contains(preferences.TurnedOnBySetups, s))
                .ThenByDescending(s => string.Equals(s, lastActive, StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(s => Contains(preferences.Aliased, s))
                .ThenBy(SourceNumber)
                .ThenBy(s => s, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();

            if (source is not null)
            {
                kept[target] = source;
                usedSources.Add(source);
            }
        }

        // A source name that is not kept goes to the first monitor Windows lists it with. That is a guess, so
        // MonitorMatching only lets such a name turn a monitor on.
        var hidden = paths
            .DistinctBy(p => p.SourceName, StringComparer.OrdinalIgnoreCase)
            .Where(p => !usedSources.Contains(p.SourceName) && kept.ContainsKey(p.Target) && CanAttach(p.SourceName))
            .OrderBy(p => SourceNumber(p.SourceName))
            .ToLookup(p => p.Target, p => p.SourceName);

        return targets
            .Where(kept.ContainsKey)
            .Select((target, i) => new PhysicalMonitor(target, kept[target], i + 1, hidden[target].ToArray()))
            .ToArray();
    }

    // The sets come from user files, so don't rely on how they were built to compare names.
    private static bool Contains(IReadOnlySet<string> names, string source) =>
        names.Contains(source, StringComparer.OrdinalIgnoreCase);

    /// <summary>The n in <c>\\.\DISPLAYn</c>, so that 3 sorts before 10.</summary>
    private static int SourceNumber(string source)
    {
        var start = source.Length;
        while (start > 0 && char.IsAsciiDigit(source[start - 1]))
        {
            start--;
        }

        return int.TryParse(source.AsSpan(start), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? number
            : int.MaxValue;
    }
}
