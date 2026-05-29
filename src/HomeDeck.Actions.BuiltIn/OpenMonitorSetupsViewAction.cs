using HomeDeck.Core.Actions;
using HomeDeck.Core.Pages;
using Microsoft.Extensions.DependencyInjection;

namespace HomeDeck.Actions.BuiltIn;

[HomeDeckAction("homedeck.view.open.monitorSetups", "Open monitor setups", Category = "View")]
public sealed class OpenMonitorSetupsViewAction : IAction
{
    public string Id => "homedeck.view.open.monitorSetups";
    public string DisplayName => "Open monitor setups";
    public string? Category => "View";

    public Task<ActionResult> ExecuteAsync(ActionContext context, CancellationToken cancellationToken)
    {
        context.Services.GetRequiredService<IDeckViewState>().OpenMonitorSetups();
        return Task.FromResult(ActionResult.Ok("Opened monitor setups view"));
    }
}

