using HomeDeck.Core.Actions;
using HomeDeck.Shared.Models;
using Microsoft.Extensions.Logging;

namespace HomeDeck.Core.Pages;

public sealed class ButtonPressHandler : IButtonPressHandler
{
    private readonly IActionInvoker _invoker;
    private readonly ILogger<ButtonPressHandler> _logger;

    public ButtonPressHandler(IActionInvoker invoker, ILogger<ButtonPressHandler> logger)
    {
        _invoker = invoker;
        _logger = logger;
    }

    public async Task<ActionResult> HandleAsync(DeckButton button, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(button);

        ActionResult? firstFailure = null;
        foreach (var invocation in button.OnPress)
        {
            var result = await _invoker.InvokeAsync(invocation, cancellationToken).ConfigureAwait(false);
            if (result.Success)
            {
                continue;
            }

            _logger.LogWarning("Action {ActionId} failed for tile {ButtonId}: {Message}",
                invocation.ActionId, button.Id, result.Message);
            firstFailure ??= result;
        }

        if (firstFailure is null)
        {
            return ActionResult.Ok();
        }

        // Name the tile, so the phone shows which one failed.
        var label = string.IsNullOrWhiteSpace(button.Title) ? button.Id : button.Title;
        return ActionResult.Fail($"Tile \"{label}\" failed: {firstFailure.Message ?? "the action did not finish."}");
    }
}
