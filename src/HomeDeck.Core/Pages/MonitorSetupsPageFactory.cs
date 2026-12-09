using HomeDeck.Core.Devices.Display;
using HomeDeck.Shared.Models;

namespace HomeDeck.Core.Pages;

/// <summary>
/// Builds the generated "Monitor setups" view that replaces the deck while it is open: Back, Save
/// current setup, one toggle per monitor, then one apply tile per saved setup. Rows grow past four
/// when the tiles need them.
/// </summary>
public static class MonitorSetupsPageFactory
{
    public const string PageId = "view:monitor-setups";

    private const int Columns = 4;
    private const int MinimumRows = 4;

    // Blue for attached, dim slate for detached: readable on a small phone screen.
    private const string ColorMonitorOn = "#0078D4";
    private const string ColorMonitorOff = "#3B3A39";
    private const string ColorSetup = "#444444";

    public static Page Create(IReadOnlyList<MonitorInfo> monitors, IReadOnlyDictionary<string, string> aliases, IReadOnlyList<MonitorSetup> setups)
    {
        ArgumentNullException.ThrowIfNull(monitors);
        ArgumentNullException.ThrowIfNull(aliases);
        ArgumentNullException.ThrowIfNull(setups);

        var tiles = new List<DeckButton>
        {
            Tile(0, "view-home", "Back to home", "↩", "#605E5C", "homedeck.view.open.home", new Dictionary<string, string?>()),
            Tile(1, "setup-save", "Save current setup", "💾", "#8764B8", "homedeck.display.setup.save", new Dictionary<string, string?>()),
        };

        foreach (var monitor in monitors.OrderByDescending(m => m.IsAttached).ThenBy(m => m.WindowsIndex))
        {
            tiles.Add(MonitorToggleTile(monitor, AliasFor(monitor, aliases), tiles.Count));
        }

        foreach (var setup in setups.OrderByDescending(s => s.CreatedAtUtc))
        {
            tiles.Add(SetupApplyTile(setup, tiles.Count));
        }

        var rows = Math.Max(MinimumRows, (tiles.Count + Columns - 1) / Columns);
        return new Page(PageId, "Monitor Setups", Columns, rows, tiles);
    }

    /// <summary>The alias under the listed name, otherwise one saved under another name of this monitor.</summary>
    private static string? AliasFor(MonitorInfo monitor, IReadOnlyDictionary<string, string> aliases) =>
        monitor.OtherNames
            .Prepend(monitor.DeviceName)
            .Select(name => aliases.GetValueOrDefault(name))
            .FirstOrDefault(alias => !string.IsNullOrWhiteSpace(alias));

    private static DeckButton MonitorToggleTile(MonitorInfo monitor, string? alias, int slot)
    {
        // For example "1: Contoso Pro 27 (HDMI)" or "3: Generic PnP Monitor (off)".
        var displayName = string.IsNullOrWhiteSpace(alias) ? monitor.FriendlyName : alias;
        var title = $"{monitor.WindowsIndex}: {displayName}";
        if (!string.IsNullOrWhiteSpace(monitor.ConnectorKind))
        {
            title += $" ({monitor.ConnectorKind})";
        }

        if (monitor.IsPrimary)
        {
            title += " ★";
        }

        if (!monitor.IsAttached)
        {
            title += " — off";
        }

        return Tile(
            slot,
            $"monitor-{Sanitize(monitor.DeviceName)}",
            title,
            "🖥",
            monitor.IsAttached ? ColorMonitorOn : ColorMonitorOff,
            "homedeck.display.toggle",
            new Dictionary<string, string?> { ["device"] = monitor.DeviceName });
    }

    private static DeckButton SetupApplyTile(MonitorSetup setup, int slot)
    {
        var enabledCount = setup.Entries.Count(e => e.IsEnabled);
        return Tile(
            slot,
            $"setup-{Sanitize(setup.Id)}",
            setup.Name,
            $"{enabledCount} on",
            ColorSetup,
            "homedeck.display.setup.apply",
            new Dictionary<string, string?> { ["setupId"] = setup.Id });
    }

    private static DeckButton Tile(
        int slot,
        string id,
        string title,
        string icon,
        string color,
        string actionId,
        Dictionary<string, string?> parameters) =>
        new(
            id,
            slot % Columns,
            slot / Columns,
            title,
            icon,
            color,
            null,
            Array.Empty<ButtonState>(),
            [new ActionInvocation(actionId, parameters)]);

    private static string Sanitize(string value) =>
        new(value.Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_').ToArray());
}
