namespace HomeDeck.Core.Actions;

/// <summary>
/// A unit of work the host can run when a button is pressed.
/// Built-in actions and (eventually) third-party plugins both implement this.
/// </summary>
public interface IAction
{
    /// <summary>Stable, fully-qualified id, e.g. <c>"homedeck.display.toggle"</c>.</summary>
    string Id { get; }

    /// <summary>User-visible name shown in the editor.</summary>
    string DisplayName { get; }

    /// <summary>Optional category for grouping in the action picker.</summary>
    string? Category { get; }

    Task<ActionResult> ExecuteAsync(ActionContext context, CancellationToken cancellationToken);
}
