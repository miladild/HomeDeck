using HomeDeck.Core.Client;
using HomeDeck.Shared.Models;

namespace HomeDeck.Core.Tests;

public class DeckBackNavigationTests
{
    private static DeckButton Tile(string id, params ActionInvocation[] actions) =>
        new(id, 0, 0, id, null, null, null, [], actions);

    private static ActionInvocation Action(string actionId, string? pageId = null) =>
        new(actionId, pageId is null ? new Dictionary<string, string?>() : new Dictionary<string, string?> { ["pageId"] = pageId });

    [Theory]
    [InlineData("homedeck.page.back")]
    [InlineData("homedeck.view.open.home")]
    public void Sub_page_finds_its_back_tile(string actionId)
    {
        var buttons = new[] { Tile("lock", Action("homedeck.keyboard.hotkey")), Tile("back", Action(actionId)) };

        Assert.Equal("back", DeckBackNavigation.FindBackButton("media", buttons)?.Id);
    }

    [Fact]
    public void A_tile_that_opens_home_is_used_when_there_is_no_back_tile()
    {
        var buttons = new[] { Tile("other", Action("homedeck.page.open", "apps")), Tile("home", Action("homedeck.page.open", "home")) };

        Assert.Equal("home", DeckBackNavigation.FindBackButton("media", buttons)?.Id);
    }

    [Theory]
    [InlineData("home")]
    [InlineData(null)]
    public void Home_and_no_page_leave_back_to_the_system(string? pageId)
    {
        Assert.Null(DeckBackNavigation.FindBackButton(pageId, [Tile("back", Action("homedeck.page.back"))]));
    }

    [Fact]
    public void A_tile_that_also_does_something_else_is_never_pressed()
    {
        var mixed = Tile("mixed", Action("homedeck.shell.launch"), Action("homedeck.page.back"));

        Assert.Null(DeckBackNavigation.FindBackButton("media", [mixed]));
    }
}
