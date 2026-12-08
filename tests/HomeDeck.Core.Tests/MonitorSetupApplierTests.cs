using HomeDeck.Core.Actions;
using HomeDeck.Core.Devices.Display;

namespace HomeDeck.Core.Tests;

public sealed class MonitorSetupApplierTests
{
    [Fact]
    public void Turns_monitors_on_before_turning_others_off()
    {
        var displays = new FakeDisplayController(
            Monitor("DISPLAY1", 1, primary: true, attached: true),
            Monitor("DISPLAY2", 2, primary: false, attached: false),
            Monitor("DISPLAY3", 3, primary: false, attached: true));

        var result = MonitorSetupApplier.Apply(displays, Setup(("DISPLAY1", true), ("DISPLAY2", true), ("DISPLAY3", false)));

        Assert.True(result.Success);
        Assert.Equal(new[] { "enable:DISPLAY2", "disable:DISPLAY3" }, displays.Calls);
    }

    [Fact]
    public void Enabling_first_lets_a_layout_turn_off_the_only_attached_monitor()
    {
        // DISPLAY3 is the only attached monitor. Turning it off is refused unless DISPLAY2 is already on.
        var displays = new FakeDisplayController(
            Monitor("DISPLAY1", 1, primary: true, attached: false),
            Monitor("DISPLAY2", 2, primary: false, attached: false),
            Monitor("DISPLAY3", 3, primary: false, attached: true));

        var result = MonitorSetupApplier.Apply(displays, Setup(("DISPLAY2", true), ("DISPLAY3", false)));

        Assert.True(result.Success);
        Assert.True(displays.IsAttached("DISPLAY2"));
        Assert.False(displays.IsAttached("DISPLAY3"));
    }

    [Fact]
    public void Keeps_going_past_a_refused_monitor_and_names_it_in_the_failure()
    {
        var displays = new FakeDisplayController(
            Monitor("DISPLAY1", 1, primary: true, attached: true),
            Monitor("DISPLAY2", 2, primary: false, attached: true));

        var result = MonitorSetupApplier.Apply(displays, Setup(("DISPLAY1", false), ("DISPLAY2", false)));

        Assert.False(result.Success);
        Assert.Contains("DISPLAY1", Message(result));
        Assert.Contains("primary", Message(result));
        Assert.False(displays.IsAttached("DISPLAY2"));
        Assert.Equal(new[] { "disable:DISPLAY1", "disable:DISPLAY2" }, displays.Calls);
    }

    [Fact]
    public void A_layout_that_already_matches_changes_nothing_and_succeeds()
    {
        var displays = new FakeDisplayController(
            Monitor("DISPLAY1", 1, primary: true, attached: true),
            Monitor("DISPLAY2", 2, primary: false, attached: true));

        var result = MonitorSetupApplier.Apply(displays, Setup(("DISPLAY1", true), ("DISPLAY2", true)));

        Assert.True(result.Success);
        Assert.Empty(displays.Calls);
    }

    [Fact]
    public void Monitors_missing_from_the_system_are_skipped()
    {
        var displays = new FakeDisplayController(Monitor("DISPLAY1", 1, primary: true, attached: true));

        var result = MonitorSetupApplier.Apply(displays, Setup(("DISPLAY9", true)));

        Assert.True(result.Success);
        Assert.Empty(displays.Calls);
    }

    private static string Message(ActionResult result) => result.Message ?? string.Empty;

    private static MonitorInfo Monitor(string deviceName, int index, bool primary, bool attached) =>
        new(deviceName, $"Monitor {index}", attached, primary, 1920, 1080, index, "HDMI");

    private static MonitorSetup Setup(params (string Device, bool Enabled)[] entries) =>
        new("layout-1", "Test layout", DateTimeOffset.UtcNow,
            entries.Select(entry => new MonitorSetupEntry(entry.Device, entry.Enabled)).ToArray());
}
