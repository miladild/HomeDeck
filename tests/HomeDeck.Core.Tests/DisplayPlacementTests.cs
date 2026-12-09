using HomeDeck.Core.Devices.Display;

namespace HomeDeck.Core.Tests;

public sealed class DisplayPlacementTests
{
    [Fact]
    public void A_new_monitor_goes_right_of_the_rightmost_one_level_with_its_top()
    {
        var position = DisplayPlacement.RightOfDesktop(
        [
            new(0, 0, 2560, 1440),
            new(2560, 200, 1920, 1080),
            new(-1920, 0, 1920, 1080),
        ]);

        Assert.Equal((4480, 200), position);
    }

    [Fact]
    public void A_new_monitor_never_lands_on_the_primary_one()
    {
        Assert.Equal((1920, 0), DisplayPlacement.RightOfDesktop([new(0, 0, 1920, 1080)]));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Monitors_that_end_at_the_same_edge_give_the_same_answer_in_any_order(bool reversed)
    {
        DesktopArea[] attached = [new(0, 0, 1920, 1080), new(0, -1080, 1920, 1080)];
        if (reversed)
        {
            Array.Reverse(attached);
        }

        Assert.Equal((1920, 0), DisplayPlacement.RightOfDesktop(attached));
    }

    [Fact]
    public void With_nothing_attached_the_monitor_goes_to_the_origin()
    {
        Assert.Equal((0, 0), DisplayPlacement.RightOfDesktop([]));
    }
}
