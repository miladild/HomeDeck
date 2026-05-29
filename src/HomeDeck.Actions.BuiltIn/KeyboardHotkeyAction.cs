using HomeDeck.Core.Actions;
using HomeDeck.Core.Devices.Input;
using Microsoft.Extensions.DependencyInjection;

namespace HomeDeck.Actions.BuiltIn;

/// <summary>
/// Sends a keyboard chord (e.g. <c>"Ctrl+Shift+M"</c>) to the foreground window.
/// Parameters: <c>hotkey</c> = the chord string.
/// </summary>
[HomeDeckAction("homedeck.keyboard.hotkey", "Send hotkey", Category = "Keyboard")]
public sealed class KeyboardHotkeyAction : IAction
{
    public string Id => "homedeck.keyboard.hotkey";
    public string DisplayName => "Send hotkey";
    public string? Category => "Keyboard";

    public Task<ActionResult> ExecuteAsync(ActionContext context, CancellationToken cancellationToken)
    {
        var hotkey = context.GetRequiredParameter("hotkey");
        var keyboard = context.Services.GetRequiredService<IKeyboardSimulator>();
        var desktopBehavior = context.Services.GetService<IDesktopHotkeyBehavior>();

        var isDesktopHotkey = string.Equals(hotkey, "Win+D", StringComparison.OrdinalIgnoreCase)
            || string.Equals(hotkey, "D+Win", StringComparison.OrdinalIgnoreCase);
        if (isDesktopHotkey)
        {
            desktopBehavior?.CaptureBeforeDesktopHotkey();
        }
        keyboard.SendHotkey(hotkey);
        if (isDesktopHotkey)
        {
            desktopBehavior?.RestoreAfterDesktopHotkey();
        }
        return Task.FromResult(ActionResult.Ok($"Sent {hotkey}"));
    }
}
