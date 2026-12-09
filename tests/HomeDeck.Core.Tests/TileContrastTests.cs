using HomeDeck.Shared.Models;

namespace HomeDeck.Core.Tests;

public sealed class TileContrastTests
{
    [Theory]
    [InlineData("#FFFFFF")]
    [InlineData("#FFD700")]
    [InlineData("#F0F0F0")]
    [InlineData("#FFFF00")]
    [InlineData("#fff")]
    [InlineData("#FFFFFFFF")]
    public void Light_backgrounds_use_dark_text(string color) =>
        Assert.True(TileContrast.UseDarkText(color));

    [Theory]
    [InlineData("#0078D4")]
    [InlineData("#000000")]
    [InlineData("#5B5FC7")]
    [InlineData("#107C10")]
    [InlineData("#605E5C")]
    [InlineData("#FF000000")]
    [InlineData("#000")]
    public void Dark_and_mid_backgrounds_use_white_text(string color) =>
        Assert.False(TileContrast.UseDarkText(color));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a colour")]
    [InlineData("#GGGGGG")]
    [InlineData("#12345")]
    [InlineData("red")]
    public void Null_or_unparsable_colours_use_white_text(string? color) =>
        Assert.False(TileContrast.UseDarkText(color));
}
