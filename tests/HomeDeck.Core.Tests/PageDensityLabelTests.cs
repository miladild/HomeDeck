using HomeDeck.Shared.Models;

namespace HomeDeck.Core.Tests;

public sealed class PageDensityLabelTests
{
    private static Page PageWith(int tiles)
    {
        var buttons = Enumerable.Range(0, tiles)
            .Select(i => new DeckButton($"b{i}", i, 0, $"B{i}", null, null, null, [], []))
            .ToArray();
        return new Page("p", "P", 4, 4, buttons);
    }

    [Fact]
    public void One_tile_is_singular() =>
        Assert.Equal("4×4 · 1 tile", PageWith(1).DensityLabel);

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Other_counts_are_plural(int tiles) =>
        Assert.Equal($"4×4 · {tiles} tiles", PageWith(tiles).DensityLabel);
}
