using HomeDeck.Core.Devices.Display;

namespace HomeDeck.Core.Tests;

public sealed class MonitorPathGroupingTests
{
    private static readonly DisplayTargetId External = new(1, 20);
    private static readonly DisplayTargetId Panel = new(1, 10);
    private static readonly DisplayTargetId UsbDock = new(2, 30);

    /// <summary>
    /// Two monitors on and the built-in panel off. Windows reports a path from every free source of an
    /// adapter to every connected monitor on it, active paths first.
    /// </summary>
    private static readonly DisplayPath[] PanelOff =
    [
        Path(External, 2, active: true),
        Path(UsbDock, 10, active: true),
        Path(UsbDock, 11),
        Path(UsbDock, 12),
        Path(Panel, 1),
        Path(Panel, 2),
        Path(Panel, 3),
        Path(Panel, 4),
        Path(External, 1),
        Path(External, 3),
        Path(External, 4),
    ];

    [Fact]
    public void Group_lists_each_physical_monitor_once()
    {
        var monitors = Group(PanelOff);

        Assert.Equal([External, UsbDock, Panel], monitors.Select(m => m.Target));
        Assert.Equal([Name(2), Name(10), Name(1)], monitors.Select(m => m.DeviceName));
        Assert.Equal([1, 2, 3], monitors.Select(m => m.WindowsIndex));
    }

    [Fact]
    public void Group_reports_the_other_names_of_a_monitor_that_is_off()
    {
        var panel = Group(PanelOff).Single(m => m.Target == Panel);

        Assert.Equal([Name(3), Name(4)], panel.HiddenNames);
    }

    [Fact]
    public void Group_orders_the_other_names_by_source_number()
    {
        DisplayPath[] paths = [Path(Panel, 10), Path(Panel, 4), Path(Panel, 3)];

        Assert.Equal([Name(4), Name(10)], Assert.Single(Group(paths)).HiddenNames);
    }

    [Fact]
    public void Group_keeps_the_active_source_of_a_monitor_that_is_on()
    {
        DisplayPath[] paths = [Path(Panel, 1), Path(Panel, 3, active: true)];

        var panel = Assert.Single(Group(paths));

        Assert.Equal(Name(3), panel.DeviceName);
        Assert.Equal([Name(1)], panel.HiddenNames);
    }

    [Fact]
    public void Group_never_gives_a_monitor_that_is_off_a_source_in_use()
    {
        DisplayPath[] paths = [Path(External, 1, active: true), Path(Panel, 1), Path(Panel, 2)];

        Assert.Equal([Name(1), Name(2)], Group(paths).Select(m => m.DeviceName));
    }

    [Fact]
    public void Group_picks_the_lowest_source_number_whatever_the_path_order()
    {
        DisplayPath[] paths = [Path(Panel, 10), Path(Panel, 4), Path(Panel, 3)];

        Assert.Equal(Name(3), Assert.Single(Group(paths)).DeviceName);
    }

    [Fact]
    public void Group_skips_sources_that_cannot_turn_the_monitor_on()
    {
        var monitors = Group(PanelOff, canAttach: source => source == Name(4));

        var panel = monitors.Single(m => m.Target == Panel);
        Assert.Equal(Name(4), panel.DeviceName);
        Assert.Empty(panel.HiddenNames);
    }

    [Fact]
    public void Group_leaves_out_a_monitor_that_is_off_and_has_no_usable_source()
    {
        var monitors = Group(PanelOff, canAttach: _ => false);

        Assert.Equal([External, UsbDock], monitors.Select(m => m.Target));
    }

    [Fact]
    public void Group_keeps_a_source_name_that_has_an_alias()
    {
        var panel = Group(PanelOff, aliased: [Name(3).ToLowerInvariant()]).Single(m => m.Target == Panel);

        Assert.Equal(Name(3), panel.DeviceName);
    }

    [Fact]
    public void Group_prefers_the_source_the_monitor_was_last_on_over_an_alias()
    {
        var monitors = Group(PanelOff, lastActive: (Panel, Name(4)), aliased: [Name(3)]);

        Assert.Equal(Name(4), monitors.Single(m => m.Target == Panel).DeviceName);
    }

    [Fact]
    public void Group_prefers_a_source_that_a_saved_setup_turns_on()
    {
        var monitors = Group(PanelOff, turnedOn: [Name(3)], lastActive: (Panel, Name(4)), aliased: [Name(1)]);

        Assert.Equal(Name(3), monitors.Single(m => m.Target == Panel).DeviceName);
    }

    [Fact]
    public void Group_lists_cloned_monitors_once_under_their_shared_source()
    {
        DisplayPath[] paths =
        [
            Path(External, 1, active: true),
            Path(Panel, 1, active: true),
            Path(Panel, 2),
        ];

        var monitor = Assert.Single(Group(paths));

        Assert.Equal(Name(1), monitor.DeviceName);
    }

    [Fact]
    public void Group_gives_two_monitors_that_are_off_different_sources()
    {
        DisplayPath[] paths = [Path(Panel, 1), Path(Panel, 2), Path(External, 1), Path(External, 2)];

        Assert.Equal([Name(1), Name(2)], Group(paths).Select(m => m.DeviceName));
    }

    private static string Name(int source) => $@"\\.\DISPLAY{source}";

    private static DisplayPath Path(DisplayTargetId target, int source, bool active = false) =>
        new(target, Name(source), active);

    private static IReadOnlyList<PhysicalMonitor> Group(
        IReadOnlyList<DisplayPath> paths,
        Func<string, bool>? canAttach = null,
        string[]? turnedOn = null,
        (DisplayTargetId Target, string Source)? lastActive = null,
        string[]? aliased = null)
    {
        var remembered = new Dictionary<DisplayTargetId, string>();
        if (lastActive is { } last)
        {
            remembered[last.Target] = last.Source;
        }

        return MonitorPathGrouping.Group(
            paths,
            // The dock's spare sources have no modes, so nothing can be turned on through them.
            canAttach ?? (source => source != Name(11) && source != Name(12)),
            new SourcePreferences(
                new HashSet<string>(turnedOn ?? []),
                remembered,
                new HashSet<string>(aliased ?? [])));
    }
}
