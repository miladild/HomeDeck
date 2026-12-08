using HomeDeck.Core.Actions;
using HomeDeck.Shared.Models;

namespace HomeDeck.Core.Pages;

/// <summary>Carries the page as it is after a change, so subscribers never rebuild it themselves.</summary>
public sealed class DeckChangedEventArgs(Page page) : EventArgs
{
    public Page Page { get; } = page;
}

/// <summary>
/// The single owner of what the deck shows and what a press does. Host and phones both go through it.
/// </summary>
public interface IDeckService
{
    /// <summary>Raised after every press or navigation, and on <see cref="NotifyChangedAsync"/>. Raised outside the action lock.</summary>
    event EventHandler<DeckChangedEventArgs>? Changed;

    Task<Page> GetCurrentPageAsync(CancellationToken cancellationToken);
    Task<ActionResult> PressAsync(string buttonId, CancellationToken cancellationToken);
    Task<ActionResult> OpenPageAsync(string pageId, CancellationToken cancellationToken);

    /// <summary>Re-announces the current page after the caller changed stored data directly.</summary>
    Task NotifyChangedAsync(CancellationToken cancellationToken);
}
