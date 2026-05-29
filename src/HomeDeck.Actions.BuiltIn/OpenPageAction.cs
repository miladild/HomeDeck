using HomeDeck.Core.Actions;
using HomeDeck.Core.Pages;
using Microsoft.Extensions.DependencyInjection;

namespace HomeDeck.Actions.BuiltIn;

[HomeDeckAction("homedeck.page.open", "Open page", Category = "Navigation")]
public sealed class OpenPageAction : IAction
{
    public string Id => "homedeck.page.open";
    public string DisplayName => "Open page";
    public string? Category => "Navigation";

    public async Task<ActionResult> ExecuteAsync(ActionContext context, CancellationToken cancellationToken)
    {
        var pageId = context.GetRequiredParameter("pageId");
        var nav = context.Services.GetRequiredService<IPageNavigationStack>();
        await nav.OpenPageAsync(pageId, cancellationToken).ConfigureAwait(false);
        return ActionResult.Ok($"Opened page {pageId}");
    }
}

