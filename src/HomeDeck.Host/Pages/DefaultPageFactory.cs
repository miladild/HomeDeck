using HomeDeck.Core.Devices.Display;
using HomeDeck.Core.Pages;
using HomeDeck.Shared.Models;
// Alias to disambiguate from Microsoft.Maui.Controls.Page.
using DeckPage = HomeDeck.Shared.Models.Page;

namespace HomeDeck.Host.Pages;

/// <summary>
/// Builds a sensible starter page so a fresh install has something to interact with:
/// one button per detected monitor (toggle attach), plus a couple of common hotkeys.
/// </summary>
public static class DefaultPageFactory
{
    private const int Columns = 4;
    private const int Rows = 4;

    public static DeckPage Create(IDisplayController displays, IMonitorSetupStore setups, IMonitorAliasStore aliases, IDeckViewState view)
    {
        return view.Current switch
        {
            DeckViewKind.MonitorSetups => CreateMonitorSetupsView(displays, aliases),
            _ => CreateHomeView(setups),
        };
    }

    private static DeckPage CreateHomeView(IMonitorSetupStore setups)
    {
        var buttons = new List<DeckButton>();
        var slot = 0;

        if (slot < Columns * Rows)
        {
            buttons.Add(MonitorSetupsEntryButton(slot++));
        }
        if (slot < Columns * Rows)
        {
            buttons.Add(HotkeyButton(slot++, "Lock PC", "Lock", "Win+L", "#5B5FC7"));
        }
        if (slot < Columns * Rows)
        {
            buttons.Add(HotkeyButton(slot++, "Show desktop", "Desktop", "Win+D", "#107C10"));
        }
        foreach (var setup in setups.GetAll().OrderByDescending(s => s.CreatedAtUtc))
        {
            if (slot >= Columns * Rows) break;
            buttons.Add(SetupButton(slot++, setup));
        }

        return new DeckPage(
            Id: "default",
            Name: "Home",
            Columns: Columns,
            Rows: Rows,
            Buttons: buttons);
    }

    private static DeckPage CreateMonitorSetupsView(IDisplayController displays, IMonitorAliasStore aliases)
    {
        var buttons = new List<DeckButton>();
        var slot = 0;

        if (slot < Columns * Rows)
        {
            buttons.Add(BackHomeButton(slot++));
        }
        if (slot < Columns * Rows)
        {
            buttons.Add(SaveSetupButton(slot++));
        }

        var monitors = displays.ListMonitors()
            .OrderByDescending(m => m.IsAttached)
            .ThenBy(m => m.WindowsIndex);
        foreach (var monitor in monitors)
        {
            if (slot >= Columns * Rows) break;
            buttons.Add(MonitorToggleButton(monitor, aliases.GetAlias(monitor.DeviceName), slot++));
        }

        return new DeckPage(
            Id: "default",
            Name: "Monitor Setups",
            Columns: Columns,
            Rows: Rows,
            Buttons: buttons);
    }

    // Mirrors Windows Settings → Display: blue-ish accent for active, dim slate for off.
    // Different enough that on/off is obvious at a glance even on a small phone screen.
    private const string ColorMonitorOn = "#0078D4";
    private const string ColorMonitorOff = "#3B3A39";

    private static DeckButton MonitorToggleButton(MonitorInfo monitor, string? alias, int slot)
    {
        var (column, row) = SlotToGrid(slot);

        // "1: Dell U2722DE (HDMI)" or "3: Generic PnP Monitor (off)"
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

        return new DeckButton(
            Id: $"monitor-{Sanitize(monitor.DeviceName)}",
            Column: column,
            Row: row,
            Title: title,
            Icon: "🖥",
            Color: monitor.IsAttached ? ColorMonitorOn : ColorMonitorOff,
            CurrentStateId: null,
            States: Array.Empty<ButtonState>(),
            OnPress: [
                new ActionInvocation(
                    "homedeck.display.toggle",
                    new Dictionary<string, string?> { ["device"] = monitor.DeviceName })
            ]);
    }

    private static DeckButton HotkeyButton(int slot, string title, string icon, string hotkey, string color)
    {
        var (column, row) = SlotToGrid(slot);
        return new DeckButton(
            Id: $"hotkey-{Sanitize(hotkey)}",
            Column: column,
            Row: row,
            Title: title,
            Icon: icon,
            Color: color,
            CurrentStateId: null,
            States: Array.Empty<ButtonState>(),
            OnPress: [
                new ActionInvocation(
                    "homedeck.keyboard.hotkey",
                    new Dictionary<string, string?> { ["hotkey"] = hotkey })
            ]);
    }

    private static DeckButton SaveSetupButton(int slot)
    {
        var (column, row) = SlotToGrid(slot);
        return new DeckButton(
            Id: "setup-save",
            Column: column,
            Row: row,
            Title: "Save current setup",
            Icon: "Save",
            Color: "#8764B8",
            CurrentStateId: null,
            States: Array.Empty<ButtonState>(),
            OnPress: [
                new ActionInvocation("homedeck.display.setup.save", new Dictionary<string, string?>())
            ]);
    }

    private static DeckButton SetupButton(int slot, MonitorSetup setup)
    {
        var (column, row) = SlotToGrid(slot);
        var enabledCount = setup.Entries.Count(e => e.IsEnabled);
        var title = setup.Name;
        return new DeckButton(
            Id: $"setup-{Sanitize(setup.Id)}",
            Column: column,
            Row: row,
            Title: title,
            Icon: $"{enabledCount} on",
            Color: "#444444",
            CurrentStateId: null,
            States: Array.Empty<ButtonState>(),
            OnPress: [
                new ActionInvocation(
                    "homedeck.display.setup.apply",
                    new Dictionary<string, string?> { ["setupId"] = setup.Id })
            ]);
    }

    private static DeckButton MonitorSetupsEntryButton(int slot)
    {
        var (column, row) = SlotToGrid(slot);
        return new DeckButton(
            Id: "view-monitor-setups",
            Column: column,
            Row: row,
            Title: "Monitor setups",
            Icon: "Display",
            Color: "#0078D4",
            CurrentStateId: null,
            States: Array.Empty<ButtonState>(),
            OnPress: [
                new ActionInvocation("homedeck.view.open.monitorSetups", new Dictionary<string, string?>())
            ]);
    }

    private static DeckButton BackHomeButton(int slot)
    {
        var (column, row) = SlotToGrid(slot);
        return new DeckButton(
            Id: "view-home",
            Column: column,
            Row: row,
            Title: "Back to home",
            Icon: "Back",
            Color: "#605E5C",
            CurrentStateId: null,
            States: Array.Empty<ButtonState>(),
            OnPress: [
                new ActionInvocation("homedeck.view.open.home", new Dictionary<string, string?>())
            ]);
    }

    private static (int Column, int Row) SlotToGrid(int slot) => (slot % Columns, slot / Columns);

    private static string Sanitize(string s) =>
        new(s.Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_').ToArray());
}
