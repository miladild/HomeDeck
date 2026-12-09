namespace HomeDeck.Shared.Models;

/// <summary>
/// A grid of buttons. Pages are the unit the client renders and the host stores.
/// </summary>
public sealed record Page(
    string Id,
    string Name,
    int Columns,
    int Rows,
    IReadOnlyList<DeckButton> Buttons)
{
    public string IconGlyph { get; init; } = "📄";
    public int TileCount => Buttons.Count;
    public string DensityLabel => $"{Columns}×{Rows} · {Buttons.Count} {(Buttons.Count == 1 ? "tile" : "tiles")}";
}
