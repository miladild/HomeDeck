using HomeDeck.Core.Actions;
using HomeDeck.Core.Devices.Display;
using Microsoft.Extensions.DependencyInjection;

namespace HomeDeck.Actions.BuiltIn;

/// <summary>
/// Toggles a monitor between attached and detached, the same way Settings → Display does.
/// Parameters: <c>device</c> = Windows device name (e.g. <c>\\.\DISPLAY2</c>).
/// </summary>
[HomeDeckAction("homedeck.display.toggle", "Toggle monitor", Category = "Display")]
public sealed class DisplayToggleAction : IAction
{
    public string Id => "homedeck.display.toggle";
    public string DisplayName => "Toggle monitor";
    public string? Category => "Display";

    public Task<ActionResult> ExecuteAsync(ActionContext context, CancellationToken cancellationToken)
    {
        var device = context.GetRequiredParameter("device");
        var displays = context.Services.GetRequiredService<IDisplayController>();
        var nowOn = displays.ToggleMonitor(device);
        return Task.FromResult(ActionResult.Ok(nowOn ? "Monitor enabled" : "Monitor disabled"));
    }
}
