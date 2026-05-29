namespace HomeDeck.Shared.Models;

/// <summary>
/// One visual variant of a button (e.g. "muted" vs "unmuted", "monitor on" vs "off").
/// The host can swap states at runtime via <c>StateUpdateMessage</c>.
/// </summary>
public sealed record ButtonState(
    string Id,
    string Title,
    string? Icon,
    string? Color);
