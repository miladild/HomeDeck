namespace HomeDeck.Shared.Models;

/// <summary>
/// A request to run a registered action with a flat bag of string parameters.
/// Parameters stay as strings on the wire so adding new action types never
/// requires a protocol change.
/// </summary>
public sealed record ActionInvocation(
    string ActionId,
    IReadOnlyDictionary<string, string?> Parameters);
