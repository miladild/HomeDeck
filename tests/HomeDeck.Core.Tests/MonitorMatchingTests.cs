using HomeDeck.Core.Devices.Display;

namespace HomeDeck.Core.Tests;

/// <summary>
/// A tile or caller that names a source which is not listed. DISPLAY3 was a TV that is now unplugged, and
/// Windows could also drive the side monitor on DISPLAY2 from that source.
/// </summary>
public sealed class MonitorMatchingTests
{
    [Fact]
    public void Toggling_another_name_of_a_monitor_that_is_on_leaves_it_on()
    {
        var displays = Displays(sideAttached: true);

        var error = Assert.Throws<InvalidOperationException>(() => displays.ToggleMonitor("DISPLAY3"));

        Assert.Equal("Monitor not found: DISPLAY3", error.Message);
        Assert.Empty(displays.Calls);
        Assert.True(displays.IsAttached("DISPLAY2"));
    }

    [Fact]
    public void Toggling_another_name_of_a_monitor_that_is_off_turns_it_on()
    {
        var displays = Displays(sideAttached: false);

        Assert.True(displays.ToggleMonitor("display3"));
        Assert.True(displays.IsAttached("DISPLAY2"));
    }

    [Fact]
    public void Toggling_the_listed_name_turns_the_monitor_off()
    {
        var displays = Displays(sideAttached: true);

        Assert.False(displays.ToggleMonitor("display2"));
        Assert.False(displays.IsAttached("DISPLAY2"));
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, "DISPLAY2")]
    public void Only_a_match_that_turns_a_monitor_on_uses_another_name(bool turningOn, string? expected)
    {
        var monitors = Displays(sideAttached: true).ListMonitors();

        var match = MonitorMatching.Find(monitors, "DISPLAY3", monitorId: null, turningOn);

        Assert.Equal(expected, match?.DeviceName);
    }

    private static FakeDisplayController Displays(bool sideAttached) => new(
        new MonitorInfo("DISPLAY1", "Main", true, true, 1920, 1080, 1, null),
        new MonitorInfo("DISPLAY2", "Side", sideAttached, false, 1920, 1080, 2, null) { OtherNames = ["DISPLAY3"] });
}
