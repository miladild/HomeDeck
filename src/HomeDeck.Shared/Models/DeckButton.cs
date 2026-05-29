namespace HomeDeck.Shared.Models;

/// <summary>
/// A single tile on a deck page. Visuals come from the active <see cref="ButtonState"/>;
/// when pressed, every action in <see cref="OnPress"/> is invoked in order on the host.
/// </summary>
public sealed record DeckButton(
    string Id,
    int Column,
    int Row,
    string Title,
    string? Icon,
    string? Color,
    string? CurrentStateId,
    IReadOnlyList<ButtonState> States,
    IReadOnlyList<ActionInvocation> OnPress)
{
    // Design v2 properties (with default values so existing buttons deserialize unchanged)
    public TileKind Kind { get; set; } = TileKind.Action;
    public string? IconOff { get; set; }
    public bool State { get; set; }
    public int Value { get; set; }
    public string? Badge { get; set; }
    public List<DeckButton>? Children { get; set; }
    public bool Destructive { get; set; }
    public bool ConfirmBeforeRun { get; set; }
    public int Span { get; set; } = 1;
}
