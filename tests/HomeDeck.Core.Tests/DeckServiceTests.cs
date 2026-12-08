using HomeDeck.Core.Actions;
using HomeDeck.Core.Devices.Display;
using HomeDeck.Core.Pages;
using HomeDeck.Shared.Models;
using Microsoft.Extensions.Logging.Abstractions;

namespace HomeDeck.Core.Tests;

public sealed class DeckServiceTests : IDisposable
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly TempDirectory _dir = new();

    public void Dispose() => _dir.Dispose();

    private sealed record Rig(
        DeckService Deck,
        FilePageRepository Pages,
        InMemoryDeckViewState View,
        FakeDisplayController Displays,
        FileMonitorSetupStore Setups);

    /// <summary>Real repository, view state, action registry, invoker and press handler in a temp folder; a fake display.</summary>
    private Rig BuildRig(params MonitorInfo[] monitors)
    {
        var pages = new FilePageRepository(_dir.Root);
        var view = new InMemoryDeckViewState();
        var displays = new FakeDisplayController(monitors);
        var setups = new FileMonitorSetupStore(_dir.Root);

        var registry = new ActionRegistry();
        registry.Register(new DelegateAction("homedeck.page.open", async (context, token) =>
        {
            await pages.OpenPageAsync(context.GetRequiredParameter("pageId"), token);
            return ActionResult.Ok();
        }));
        registry.Register(new DelegateAction("homedeck.view.open.home", (_, _) =>
        {
            view.OpenHome();
            return Task.FromResult(ActionResult.Ok());
        }));
        registry.Register(new DelegateAction("homedeck.display.toggle", (context, _) =>
        {
            var nowOn = displays.ToggleMonitor(context.GetRequiredParameter("device"));
            return Task.FromResult(ActionResult.Ok(nowOn ? "Monitor enabled" : "Monitor disabled"));
        }));

        var invoker = new ActionInvoker(registry, new NoServices(), NullLogger<ActionInvoker>.Instance);
        var presses = new ButtonPressHandler(invoker, NullLogger<ButtonPressHandler>.Instance);
        var deck = new DeckService(pages, pages, view, presses, displays, setups, setups, NullLogger<DeckService>.Instance);
        return new Rig(deck, pages, view, displays, setups);
    }

    [Fact]
    public async Task Pressing_an_unknown_tile_fails_without_throwing_and_re_announces_the_page()
    {
        var rig = BuildRig();
        var received = new List<Page>();
        rig.Deck.Changed += (_, e) => received.Add(e.Page);

        var result = await rig.Deck.PressAsync("no-such-tile", Ct);

        Assert.False(result.Success);
        Assert.Contains("no longer on this page", Message(result));
        Assert.Equal("home", Assert.Single(received).Id);
    }

    [Fact]
    public async Task Pressing_a_navigation_tile_opens_the_page_and_raises_changed_with_it()
    {
        var rig = BuildRig();
        var received = new List<Page>();
        rig.Deck.Changed += (_, e) => received.Add(e.Page);

        var result = await rig.Deck.PressAsync("open-pages", Ct);

        Assert.True(result.Success);
        Assert.Equal("pages", Assert.Single(received).Id);
        Assert.Equal("pages", (await rig.Deck.GetCurrentPageAsync(Ct)).Id);
    }

    [Fact]
    public async Task A_subscriber_that_throws_does_not_break_the_press_or_the_other_subscribers()
    {
        var rig = BuildRig();
        rig.Deck.Changed += (_, _) => throw new InvalidOperationException("subscriber failed");
        var received = new List<Page>();
        rig.Deck.Changed += (_, e) => received.Add(e.Page);

        var result = await rig.Deck.PressAsync("open-pages", Ct);

        Assert.True(result.Success);
        Assert.Equal("pages", Assert.Single(received).Id);
    }

    [Fact]
    public async Task The_first_failing_action_result_is_returned_to_the_presser()
    {
        var rig = BuildRig(Monitor("DISPLAY1", 1, primary: true, attached: true), Monitor("DISPLAY2", 2, primary: false, attached: true));
        rig.View.OpenMonitorSetups();

        var result = await rig.Deck.PressAsync("monitor-DISPLAY1", Ct);

        Assert.False(result.Success);
        Assert.Contains("primary", Message(result));
        Assert.True(rig.Displays.IsAttached("DISPLAY1"));
    }

    [Fact]
    public async Task The_generated_monitor_view_lists_back_save_attached_monitors_then_saved_setups()
    {
        var rig = BuildRig(
            Monitor("DISPLAY1", 1, primary: true, attached: true),
            Monitor("DISPLAY2", 2, primary: false, attached: false),
            Monitor("DISPLAY3", 3, primary: false, attached: true));
        var saved = rig.Setups.SaveCurrent("Desk", rig.Displays.ListMonitors());
        rig.View.OpenMonitorSetups();

        var page = await rig.Deck.GetCurrentPageAsync(Ct);

        Assert.Equal(MonitorSetupsPageFactory.PageId, page.Id);
        Assert.Equal(
            new[] { "view-home", "setup-save", "monitor-DISPLAY1", "monitor-DISPLAY3", "monitor-DISPLAY2", $"setup-{saved.Id}" },
            page.Buttons.Select(b => b.Id));
        Assert.Equal(4, page.Rows);
        var firstMonitor = page.Buttons[2];
        Assert.Equal("homedeck.display.toggle", Assert.Single(firstMonitor.OnPress).ActionId);
        Assert.Equal("DISPLAY1", firstMonitor.OnPress[0].Parameters["device"]);
    }

    [Fact]
    public async Task The_monitor_view_grows_past_four_rows_when_the_tiles_need_them()
    {
        var rig = BuildRig(Monitor("DISPLAY1", 1, primary: true, attached: true));
        for (var i = 0; i < 14; i++)
        {
            rig.Setups.SaveCurrent($"Layout {i}", rig.Displays.ListMonitors());
        }

        rig.View.OpenMonitorSetups();
        var page = await rig.Deck.GetCurrentPageAsync(Ct);

        Assert.Equal(17, page.Buttons.Count);
        Assert.Equal(5, page.Rows);
    }

    [Fact]
    public async Task Monitor_tiles_toggle_through_the_display_and_respect_its_guards()
    {
        var rig = BuildRig(Monitor("DISPLAY1", 1, primary: true, attached: true), Monitor("DISPLAY2", 2, primary: false, attached: true));
        rig.View.OpenMonitorSetups();

        var refused = await rig.Deck.PressAsync("monitor-DISPLAY1", Ct);
        var toggled = await rig.Deck.PressAsync("monitor-DISPLAY2", Ct);

        Assert.False(refused.Success);
        Assert.True(rig.Displays.IsAttached("DISPLAY1"));
        Assert.True(toggled.Success);
        Assert.False(rig.Displays.IsAttached("DISPLAY2"));
    }

    [Fact]
    public async Task Opening_an_unknown_page_fails_and_keeps_the_monitor_view()
    {
        var rig = BuildRig();
        rig.View.OpenMonitorSetups();

        var result = await rig.Deck.OpenPageAsync("missing", Ct);

        Assert.False(result.Success);
        Assert.Equal(DeckViewKind.MonitorSetups, rig.View.Current);
    }

    [Fact]
    public async Task Opening_a_page_leaves_the_monitor_view_for_that_page()
    {
        var rig = BuildRig();
        rig.View.OpenMonitorSetups();

        var result = await rig.Deck.OpenPageAsync("settings", Ct);

        Assert.True(result.Success);
        Assert.Equal(DeckViewKind.Home, rig.View.Current);
        Assert.Equal("settings", (await rig.Deck.GetCurrentPageAsync(Ct)).Id);
    }

    [Fact]
    public async Task Back_with_no_history_from_a_sub_page_goes_home_while_the_monitor_view_is_open()
    {
        var rig = BuildRig();
        await rig.Pages.SetActiveAsync("settings", Ct);
        rig.View.OpenMonitorSetups();

        Assert.True(await rig.Pages.GoBackAsync(Ct));

        Assert.Equal("home", (await rig.Pages.GetActiveAsync(Ct)).Id);
    }

    [Fact]
    public async Task NotifyChangedAsync_announces_the_current_page()
    {
        var rig = BuildRig();
        var received = new List<Page>();
        rig.Deck.Changed += (_, e) => received.Add(e.Page);

        await rig.Deck.NotifyChangedAsync(Ct);

        Assert.Equal("home", Assert.Single(received).Id);
    }

    private static string Message(ActionResult result) => result.Message ?? string.Empty;

    private static MonitorInfo Monitor(string deviceName, int index, bool primary, bool attached) =>
        new(deviceName, $"Monitor {index}", attached, primary, 1920, 1080, index, "HDMI");
}
