using HomeDeck.Core.Devices.Display;

namespace HomeDeck.Core.Tests;

public sealed class DisplayModeSelectionTests
{
    [Fact]
    public void SelectBestModeIndex_picks_largest_area()
    {
        var modes = new ModeCandidate[]
        {
            new(1920, 1080, 60),
            new(2560, 1440, 60),
            new(1280, 720, 60),
        };
        Assert.Equal(1, DisplayModeSelection.SelectBestModeIndex(modes));
    }

    [Fact]
    public void SelectBestModeIndex_tie_on_area_uses_higher_refresh()
    {
        var modes = new ModeCandidate[]
        {
            new(2560, 1440, 60),
            new(2560, 1440, 144),
        };
        Assert.Equal(1, DisplayModeSelection.SelectBestModeIndex(modes));
    }

    [Fact]
    public void SelectBestModeIndex_empty_returns_minus_one()
    {
        Assert.Equal(-1, DisplayModeSelection.SelectBestModeIndex(Array.Empty<ModeCandidate>()));
    }

    [Fact]
    public void SelectBestModeIndex_single_returns_zero()
    {
        var modes = new[] { new ModeCandidate(800, 600, 60) };
        Assert.Equal(0, DisplayModeSelection.SelectBestModeIndex(modes));
    }
}
