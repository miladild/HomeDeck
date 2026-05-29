using HomeDeck.Core.Actions;
using HomeDeck.Core.Pages;
using Microsoft.Extensions.DependencyInjection;

namespace HomeDeck.Actions.BuiltIn;

[HomeDeckAction("homedeck.page.back", "Back page", Category = "Navigation")]
public sealed class BackPageAction : IAction
{
    public string Id => "homedeck.page.back";
    public string DisplayName => "Back page";
    public string? Category => "Navigation";

    public async Task<ActionResult> ExecuteAsync(ActionContext context, CancellationToken cancellationToken)
    {
        var nav = context.Services.GetRequiredService<IPageNavigationStack>();
        var ok = await nav.GoBackAsync(cancellationToken).ConfigureAwait(false);
        return ok ? ActionResult.Ok("Back") : ActionResult.Fail("No previous page.");
    }
}

