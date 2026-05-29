using HomeDeck.Core.Actions;
using HomeDeck.Core.Devices.Display;
using Microsoft.Extensions.DependencyInjection;

namespace HomeDeck.Actions.BuiltIn;

[HomeDeckAction("homedeck.display.setup.save", "Save monitor setup", Category = "Display")]
public sealed class DisplaySaveSetupAction : IAction
{
    public string Id => "homedeck.display.setup.save";
    public string DisplayName => "Save monitor setup";
    public string? Category => "Display";

    public Task<ActionResult> ExecuteAsync(ActionContext context, CancellationToken cancellationToken)
    {
        var displays = context.Services.GetRequiredService<IDisplayController>();
        var store = context.Services.GetRequiredService<IMonitorSetupStore>();
        var name = context.GetParameter("name");
        var setup = store.SaveCurrent(name, displays.ListMonitors());
        return Task.FromResult(ActionResult.Ok($"Saved setup '{setup.Name}'"));
    }
}

