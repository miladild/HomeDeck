using HomeDeck.Core.Actions;
using HomeDeck.Core.Devices.Display;
using Microsoft.Extensions.DependencyInjection;

namespace HomeDeck.Actions.BuiltIn;

[HomeDeckAction("homedeck.display.setup.apply", "Apply monitor setup", Category = "Display")]
public sealed class DisplayApplySetupAction : IAction
{
    public string Id => "homedeck.display.setup.apply";
    public string DisplayName => "Apply monitor setup";
    public string? Category => "Display";

    public Task<ActionResult> ExecuteAsync(ActionContext context, CancellationToken cancellationToken)
    {
        var setupId = context.GetRequiredParameter("setupId");
        var displays = context.Services.GetRequiredService<IDisplayController>();
        var store = context.Services.GetRequiredService<IMonitorSetupStore>();
        var setup = store.GetById(setupId);
        if (setup is null)
            return Task.FromResult(ActionResult.Fail($"Setup not found: {setupId}"));

        // The applier enables before it disables and keeps going past a refused monitor.
        return Task.FromResult(MonitorSetupApplier.Apply(displays, setup));
    }
}

