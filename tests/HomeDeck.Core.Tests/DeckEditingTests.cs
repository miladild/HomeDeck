using HomeDeck.Core.Pages;
using HomeDeck.Shared.Models;

namespace HomeDeck.Core.Tests;

public sealed class DeckEditingTests : IDisposable
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly TempDirectory _dir = new();

    public void Dispose() => _dir.Dispose();

    private static DeckButton Tile(string id, int column = 0, int row = 0, params ActionInvocation[] actions) =>
        new(id, column, row, id, null, null, null, [], actions);

    private static ActionInvocation Open(string pageId) =>
        new("homedeck.page.open", new Dictionary<string, string?> { ["pageId"] = pageId });

    private static ActionInvocation Back() => new("homedeck.page.back", new Dictionary<string, string?>());

    private static Page Grid(params DeckButton[] buttons) => new("p", "P", 2, 1, buttons);

    private static string Layout(Page page) =>
        string.Join(" ", page.Buttons.Select(b => $"{b.Id}:{b.Column},{b.Row}"));

    [Fact]
    public void A_new_tile_goes_last_and_the_grid_grows()
    {
        var page = DeckEditing.AddButton(Grid(Tile("a"), Tile("b", 1)), Tile("c"));

        Assert.Equal("a:0,0 b:1,0 c:0,1", Layout(page));
        Assert.Equal(2, page.Rows);
    }

    [Fact]
    public void Removing_a_tile_closes_the_gap_in_reading_order()
    {
        // Stored out of order on purpose: position, not list order, is what the user sees.
        var page = DeckEditing.RemoveButton(Grid(Tile("c", 0, 1), Tile("a"), Tile("b", 1)), "a");

        Assert.Equal("b:0,0 c:1,0", Layout(page));
    }

    [Theory]
    [InlineData("a", 1, "b:0,0 a:1,0 c:0,1")]
    [InlineData("c", -1, "a:0,0 c:1,0 b:0,1")]
    [InlineData("a", 10, "b:0,0 c:1,0 a:0,1")]
    public void Moving_a_tile_changes_its_place_and_stops_at_the_ends(string id, int offset, string expected)
    {
        var page = Grid(Tile("a"), Tile("b", 1), Tile("c", 0, 1));

        Assert.Equal(expected, Layout(DeckEditing.MoveButton(page, id, offset)));
    }

    [Theory]
    [InlineData("a", -1)]
    [InlineData("b", 1)]
    [InlineData("missing", 1)]
    public void A_move_that_goes_nowhere_returns_the_same_page(string id, int offset)
    {
        var page = Grid(Tile("a"), Tile("b", 1));

        Assert.Same(page, DeckEditing.MoveButton(page, id, offset));
    }

    [Fact]
    public void A_wide_tile_wraps_and_keeps_its_other_settings()
    {
        var wide = Tile("w", 0, 1) with { Span = 2, Badge = "new" };

        var page = DeckEditing.AddButton(Grid(Tile("a")), wide);

        Assert.Equal("a:0,0 w:0,1", Layout(page));
        Assert.Equal((2, "new"), (page.Buttons[1].Span, page.Buttons[1].Badge));
    }

    [Fact]
    public void Links_to_a_page_are_removed_with_tiles_that_did_nothing_else()
    {
        var page = Grid(
            Tile("only", 0, 0, Open("gone")),
            Tile("also", 1, 0, Open("gone"), Back()),
            Tile("keep", 0, 1, Open("stays")));

        var result = DeckEditing.RemoveLinksTo(page, "gone");

        Assert.Equal("also:0,0 keep:1,0", Layout(result));
        Assert.Equal("homedeck.page.back", Assert.Single(result.Buttons[0].OnPress).ActionId);
    }

    [Fact]
    public async Task Deleting_a_page_removes_its_links_and_is_saved()
    {
        var repo = new FilePageRepository(_dir.Root);
        await repo.OpenPageAsync("settings", Ct);

        await repo.DeleteAsync("settings", Ct);

        var reloaded = new FilePageRepository(_dir.Root);
        var pages = await reloaded.GetAllAsync(Ct);
        Assert.DoesNotContain(pages, p => p.Id == "settings");
        Assert.DoesNotContain(pages.SelectMany(p => p.Buttons), b => b.Id == "open-settings");
        Assert.Equal("home", (await reloaded.GetActiveAsync(Ct)).Id);
    }

    [Theory]
    [InlineData("home")]
    [InlineData("missing")]
    public async Task The_home_page_and_unknown_pages_cannot_be_deleted(string pageId)
    {
        var repo = new FilePageRepository(_dir.Root);

        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.DeleteAsync(pageId, Ct));
        Assert.Equal(3, (await repo.GetAllAsync(Ct)).Count);
    }
}
