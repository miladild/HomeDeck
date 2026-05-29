namespace HomeDeck.Core.Pages;

/// <summary>
/// Resolves a press from "page X button Y" into the configured actions and runs them.
/// </summary>
public interface IButtonPressHandler
{
    Task HandleAsync(string pageId, string buttonId, CancellationToken cancellationToken);
}
