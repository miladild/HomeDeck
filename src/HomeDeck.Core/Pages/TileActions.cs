using HomeDeck.Core.Devices.Input;
using HomeDeck.Shared.Models;

namespace HomeDeck.Core.Pages;

/// <summary>What the editor offers for a field: free text, or a list of things that exist on this PC.</summary>
public enum TileFieldKind
{
    Text,
    Page,
    Monitor,
    Setup,
}

public sealed record TileActionField(
    string Key,
    string Label,
    TileFieldKind Kind = TileFieldKind.Text,
    bool Required = true,
    string Placeholder = "");

public sealed record TileActionType(string ActionId, string Name, IReadOnlyList<TileActionField> Fields);

/// <summary>The actions a tile can be given in the PC editor, and the settings each one needs.</summary>
public static class TileActions
{
    private const string Hotkey = "homedeck.keyboard.hotkey";
    private const string Launch = "homedeck.shell.launch";

    public static IReadOnlyList<TileActionType> All { get; } =
    [
        new(Hotkey, "Press keys (hotkey or media key)",
            [new("hotkey", "Keys", Placeholder: "Ctrl+Shift+M, MediaPlayPause, VolumeUp")]),
        new(Launch, "Open a program, file or website",
        [
            new("path", "Program, file or address", Placeholder: "notepad.exe or https://example.com"),
            new("args", "Arguments (optional)", Required: false),
        ]),
        new("homedeck.page.open", "Open a page", [new("pageId", "Page", TileFieldKind.Page)]),
        new("homedeck.page.back", "Go back", []),
        new("homedeck.view.open.monitorSetups", "Show monitor setups", []),
        new("homedeck.view.open.home", "Go to the home page", []),
        new("homedeck.display.toggle", "Turn a monitor on or off",
            [new("device", "Monitor", TileFieldKind.Monitor)]),
        new("homedeck.display.setup.apply", "Apply a monitor setup",
            [new("setupId", "Setup", TileFieldKind.Setup)]),
        new("homedeck.display.setup.save", "Save the current monitor setup", []),
    ];

    public static TileActionType? Find(string actionId) => All.FirstOrDefault(a => a.ActionId == actionId);

    /// <summary>
    /// Builds the invocation to store, keeping only the fields the action reads. Null, with a sentence
    /// for the user in <paramref name="error"/>, when a setting is missing or cannot work.
    /// </summary>
    public static ActionInvocation? TryCreate(
        string actionId,
        IReadOnlyDictionary<string, string?> values,
        out string? error)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (Find(actionId) is not { } type)
        {
            error = "Choose an action.";
            return null;
        }

        var parameters = new Dictionary<string, string?>();
        foreach (var field in type.Fields)
        {
            var value = values.GetValueOrDefault(field.Key)?.Trim();

            // Explorer's "Copy as path" puts quotes around the path.
            if (field.Key == "path" && value is ['"', .., '"'])
            {
                value = value[1..^1].Trim();
            }

            if (string.IsNullOrEmpty(value))
            {
                if (field.Required)
                {
                    error = $"Fill in \"{field.Label}\".";
                    return null;
                }

                continue;
            }

            parameters[field.Key] = value;
        }

        if (actionId == Hotkey && HotkeyError(parameters["hotkey"]!) is { } wrong)
        {
            error = wrong;
            return null;
        }

        error = null;
        return new ActionInvocation(actionId, parameters);
    }

    private static string? HotkeyError(string hotkey)
    {
        try
        {
            return HotkeyParser.Parse(hotkey).MainKey == VirtualKey.None
                ? "Add a key to press, such as the M in Ctrl+M."
                : null;
        }
        catch (FormatException ex)
        {
            return ex.Message;
        }
    }
}
