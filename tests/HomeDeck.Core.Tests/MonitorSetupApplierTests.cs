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

    [Fact]
    public void An_entry_under_another_name_of_a_monitor_that_is_off_turns_it_on()
    {
        var displays = new FakeDisplayController(
            Monitor("DISPLAY2", 1, primary: true, attached: true),
            Monitor("DISPLAY1", 2, primary: false, attached: false) with { OtherNames = ["DISPLAY3", "DISPLAY4"] });

        var result = MonitorSetupApplier.Apply(displays, Setup(("display3", true)));

        Assert.True(result.Success);
        Assert.Equal(new[] { "enable:DISPLAY1" }, displays.Calls);
    }

    /// <summary>
    /// DISPLAY3 was a TV that is now unplugged. Windows could also drive the side monitor from that source,
    /// which says nothing about which of the two the setup meant.
    /// </summary>
    [Theory]
    [InlineData(null, null)]
    [InlineData("TTT0009", null)]
    [InlineData("BBB0002", null)]
    [InlineData(null, "BBB0002")]
    public void An_off_entry_under_another_name_never_turns_a_monitor_off(string? savedModel, string? sideModel)
    {
        var displays = new FakeDisplayController(
            Monitor("DISPLAY1", 1, primary: true, attached: true),
            Monitor("DISPLAY2", 2, primary: false, attached: true) with
            {
                MonitorId = sideModel is null ? null : Id(sideModel, 2),
                OtherNames = ["DISPLAY3"],
            });

        var result = MonitorSetupApplier.Apply(
            displays,
            Setup(new MonitorSetupEntry("DISPLAY3", false, savedModel is null ? null : Id(savedModel, 3))));

        Assert.True(result.Success);
        Assert.Empty(displays.Calls);
    }

    [Fact]
    public void An_off_entry_with_a_listed_id_turns_that_monitor_off_even_under_another_name()
    {
        var displays = new FakeDisplayController(
            Monitor("DISPLAY1", 1, primary: true, attached: true),
            Monitor("DISPLAY2", 2, primary: false, attached: true) with
            {
                MonitorId = Id("BBB0002", 2),
                OtherNames = ["DISPLAY3"],
            });

        MonitorSetupApplier.Apply(displays, Setup(new MonitorSetupEntry("DISPLAY3", false, Id("BBB0002", 2))));

        Assert.Equal(new[] { "disable:DISPLAY2" }, displays.Calls);
    }

    [Fact]
    public void A_name_that_stops_being_listed_while_applying_does_not_turn_another_monitor_off()
    {
        var displays = new FakeDisplayController(
            Monitor("DISPLAY1", 1, primary: true, attached: true),
            Monitor("DISPLAY2", 2, primary: false, attached: false),
            Monitor("DISPLAY4", 3, primary: false, attached: true),
            Monitor("DISPLAY3", 4, primary: false, attached: false));
        displays.AfterEnable = monitors =>
        {
            monitors.RemoveAll(m => m.DeviceName == "DISPLAY3");
            monitors[2] = monitors[2] with { OtherNames = ["DISPLAY3"] };
        };

        MonitorSetupApplier.Apply(displays, Setup(("DISPLAY2", true), ("DISPLAY3", false)));

        Assert.Equal(new[] { "enable:DISPLAY2" }, displays.Calls);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Entries_that_disagree_about_one_monitor_leave_it_on(bool listedWanted, bool otherWanted)
    {
        var displays = new FakeDisplayController(
            Monitor("DISPLAY2", 1, primary: true, attached: true),
            Monitor("DISPLAY1", 2, primary: false, attached: true) with { OtherNames = ["DISPLAY3"] });

        var result = MonitorSetupApplier.Apply(displays, Setup(("DISPLAY1", listedWanted), ("DISPLAY3", otherWanted)));

        Assert.True(result.Success);
        Assert.Empty(displays.Calls);
    }

    [Fact]
    public void Entries_that_disagree_about_a_monitor_that_is_off_turn_it_on_once()
    {
        var displays = new FakeDisplayController(
            Monitor("DISPLAY2", 1, primary: true, attached: true),
            Monitor("DISPLAY1", 2, primary: false, attached: false) with { OtherNames = ["DISPLAY3"] });

        MonitorSetupApplier.Apply(displays, Setup(("DISPLAY1", false), ("DISPLAY3", true)));

        Assert.Equal(new[] { "enable:DISPLAY1" }, displays.Calls);
    }

    [Fact]
    public void A_saved_id_finds_the_monitor_under_a_new_name()
    {
        // The two monitors have swapped source names since the setup was saved.
        var displays = new FakeDisplayController(
            Monitor("DISPLAY2", 1, primary: true, attached: true) with { MonitorId = Id("AAA0001", 1) },
            Monitor("DISPLAY1", 2, primary: false, attached: true) with { MonitorId = Id("BBB0002", 2) });

        var result = MonitorSetupApplier.Apply(displays, Setup(
            new MonitorSetupEntry("DISPLAY1", true, Id("AAA0001", 1)),
            new MonitorSetupEntry("DISPLAY2", false, Id("BBB0002", 2))));

        Assert.True(result.Success);
        Assert.Equal(new[] { "disable:DISPLAY1" }, displays.Calls);
    }

    [Fact]
    public void A_monitor_that_has_a_new_id_is_still_found_by_name()
    {
        var displays = new FakeDisplayController(
            Monitor("DISPLAY1", 1, primary: true, attached: true),
            Monitor("DISPLAY2", 2, primary: false, attached: true) with { MonitorId = Id("BBB0002", 7) });

        MonitorSetupApplier.Apply(displays, Setup(new MonitorSetupEntry("DISPLAY2", false, Id("BBB0002", 2))));

        Assert.Equal(new[] { "disable:DISPLAY2" }, displays.Calls);
    }

    [Fact]
    public void A_different_model_under_a_saved_name_is_left_alone()
    {
        var displays = new FakeDisplayController(
            Monitor("DISPLAY1", 1, primary: true, attached: true),
            Monitor("DISPLAY2", 2, primary: false, attached: true) with { MonitorId = Id("CCC0003", 3) });

        var result = MonitorSetupApplier.Apply(displays, Setup(new MonitorSetupEntry("DISPLAY2", false, Id("BBB0002", 2))));

        Assert.True(result.Success);
        Assert.Empty(displays.Calls);
    }

    [Fact]
    public void An_unplugged_monitors_entry_does_not_override_the_entry_with_the_listed_id()
    {
        // The missing monitor was saved as on, under a name an identical one now has.
        var displays = new FakeDisplayController(
            Monitor("DISPLAY1", 1, primary: true, attached: true),
            Monitor("DISPLAY2", 2, primary: false, attached: true) with { MonitorId = Id("BBB0002", 2) });

        MonitorSetupApplier.Apply(displays, Setup(
            new MonitorSetupEntry("DISPLAY2", true, Id("BBB0002", 9)),
            new MonitorSetupEntry("DISPLAY3", false, Id("BBB0002", 2))));

        Assert.Equal(new[] { "disable:DISPLAY2" }, displays.Calls);
    }

    [Fact]
    public void A_monitor_that_moves_to_another_name_while_applying_is_followed()
    {
        var displays = new FakeDisplayController(
            Monitor("DISPLAY1", 1, primary: true, attached: true),
            Monitor("DISPLAY2", 2, primary: false, attached: false) with { MonitorId = Id("AAA0001", 1) },
            Monitor("DISPLAY3", 3, primary: false, attached: false) with { MonitorId = Id("BBB0002", 2) });
        displays.AfterEnable = monitors =>
        {
            if (!monitors[2].IsAttached)
            {
                monitors[2] = monitors[2] with { DeviceName = "DISPLAY4" };
            }
        };

        MonitorSetupApplier.Apply(displays, Setup(
            new MonitorSetupEntry("DISPLAY2", true, Id("AAA0001", 1)),
            new MonitorSetupEntry("DISPLAY3", true, Id("BBB0002", 2))));

        Assert.Equal(new[] { "enable:DISPLAY2", "enable:DISPLAY4" }, displays.Calls);
    }

    [Theory]
    [InlineData("DISPLAY1", null)]
    [InlineData("DISPLAY9", "AAA0001")]
    public void The_primary_monitor_stays_on_however_a_setup_names_it(string name, string? model)
    {
        var displays = new FakeDisplayController(
            Monitor("DISPLAY1", 1, primary: true, attached: true) with { MonitorId = Id("AAA0001", 1) },
            Monitor("DISPLAY2", 2, primary: false, attached: true));

        var result = MonitorSetupApplier.Apply(
            displays, Setup(new MonitorSetupEntry(name, false, model is null ? null : Id(model, 1))));

        Assert.False(result.Success);
        Assert.Contains("primary", Message(result));
        Assert.True(displays.IsAttached("DISPLAY1"));
    }

    [Fact]
    public void The_last_attached_monitor_stays_on_when_a_setup_turns_everything_off()
    {
        var displays = new FakeDisplayController(
            Monitor("DISPLAY1", 1, primary: false, attached: true),
            Monitor("DISPLAY2", 2, primary: false, attached: true) with { MonitorId = Id("BBB0002", 2) });

        var result = MonitorSetupApplier.Apply(displays, Setup(
            new MonitorSetupEntry("DISPLAY1", false),
            new MonitorSetupEntry("DISPLAY9", false, Id("BBB0002", 2))));

        Assert.False(result.Success);
        Assert.Contains("only attached", Message(result));
        Assert.Single(displays.ListMonitors(), m => m.IsAttached);
    }

    private static string Id(string model, int output) => $@"\\?\DISPLAY#{model}#0&test&0&UID{output}#{{class}}";

    private static MonitorSetup Setup(params MonitorSetupEntry[] entries) =>
        new("layout-1", "Test layout", DateTimeOffset.UtcNow, entries);

    private static string Message(ActionResult result) => result.Message ?? string.Empty;

    private static MonitorInfo Monitor(string deviceName, int index, bool primary, bool attached) =>
        new(deviceName, $"Monitor {index}", attached, primary, 1920, 1080, index, "HDMI");

    private static MonitorSetup Setup(params (string Device, bool Enabled)[] entries) =>
        Setup(entries.Select(entry => new MonitorSetupEntry(entry.Device, entry.Enabled)).ToArray());
}
