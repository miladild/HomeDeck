using HomeDeck.Core.Actions;
using Microsoft.Extensions.Logging;

namespace HomeDeck.Core.Pages;

public sealed class ButtonPressHandler : IButtonPressHandler
{
    private readonly IPageRepository _pages;
    private readonly IActionInvoker _invoker;
    private readonly ILogger<ButtonPressHandler> _logger;

    public ButtonPressHandler(IPageRepository pages, IActionInvoker invoker, ILogger<ButtonPressHandler> logger)
    {
        _pages = pages;
        _invoker = invoker;
        _logger = logger;
    }

    public async Task HandleAsync(string pageId, string buttonId, CancellationToken cancellationToken)
    {
        var button = await _pages.FindButtonAsync(pageId, buttonId, cancellationToken).ConfigureAwait(false);
        if (button is null)
        {
            _logger.LogWarning("Press for unknown button {ButtonId} on page {PageId}", buttonId, pageId);
            return;
        }

        foreach (var invocation in button.OnPress)
        {
            var result = await _invoker.InvokeAsync(invocation, cancellationToken).ConfigureAwait(false);
            if (!result.Success)
            {
                _logger.LogWarning("Action {ActionId} failed for button {ButtonId}: {Message}",
                    invocation.ActionId, buttonId, result.Message);
            }
        }
    }
}
