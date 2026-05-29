using HomeDeck.Core.Actions;
using HomeDeck.Core.Pages;
using Microsoft.Extensions.DependencyInjection;

namespace HomeDeck.Actions.BuiltIn;

[HomeDeckAction("homedeck.view.open.home", "Open home view", Category = "View")]
public sealed class OpenHomeViewAction : IAction
{
    public string Id => "homedeck.view.open.home";
    public string DisplayName => "Open home view";
    public string? Category => "View";

    public Task<ActionResult> ExecuteAsync(ActionContext context, CancellationToken cancellationToken)
    {
        context.Services.GetRequiredService<IDeckViewState>().OpenHome();
        return Task.FromResult(ActionResult.Ok("Opened home view"));
    }
}

