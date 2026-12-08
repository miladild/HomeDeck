using HomeDeck.Core.Actions;
using HomeDeck.Shared.Models;

namespace HomeDeck.Core.Pages;

/// <summary>
/// Runs the actions configured on a tile. Every action runs in order; the result is the first failure, or success.
/// </summary>
public interface IButtonPressHandler
{
    Task<ActionResult> HandleAsync(DeckButton button, CancellationToken cancellationToken);
}
