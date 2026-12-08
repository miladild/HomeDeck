using HomeDeck.Core.Pages;
using HomeDeck.Shared.Models;

namespace HomeDeck.Core.Tests;

public sealed class DeckButtonSyncTests
{
    private static DeckButton Tile(string id, string title = "Tile", int column = 0, int row = 0) => new(
        id,
        column,
        row,
        title,
        "icon",
        "#123456",
        null,
        [new ButtonState("off", "Off", null, null)],
        [new ActionInvocation("homedeck.page.open", new Dictionary<string, string?> { ["pageId"] = "pages" })]);

    [Fact]
    public void LooksSame_compares_contents_so_equal_tiles_with_new_lists_match()
    {
        Assert.True(DeckButtonSync.LooksSame(Tile("a"), Tile("a")));
    }

    [Theory]
    [InlineData("title")]
    [InlineData("badge")]
    [InlineData("kind")]
    [InlineData("state")]
    [InlineData("parameter")]
    [InlineData("children")]
    [InlineData("span")]
    public void LooksSame_detects_a_change_in_any_rendered_field(string field)
    {
        var original = Tile("a");

        var changed = field switch
        {
            "title" => original with { Title = "Other" },
            "badge" => original with { Badge = "3" },
            "kind" => original with { Kind = TileKind.Toggle },
            "state" => original with { States = [new ButtonState("on", "On", null, null)] },
            "parameter" => original with
            {
                OnPress = [new ActionInvocation("homedeck.page.open", new Dictionary<string, string?> { ["pageId"] = "settings" })],
            },
            "children" => original with { Children = [Tile("child")] },
            "span" => original with { Span = 2 },
            _ => throw new ArgumentOutOfRangeException(nameof(field)),
        };

        Assert.False(DeckButtonSync.LooksSame(original, changed));
    }

    [Fact]
    public void Apply_leaves_unchanged_tiles_in_place_and_replaces_only_the_changed_one()
    {
        var first = Tile("a");
        var second = Tile("b", "Second");
        var target = new List<DeckButton> { first, second };
        var source = new List<DeckButton> { Tile("a"), Tile("b", "Renamed") };

        DeckButtonSync.Apply(target, source);

        Assert.Same(first, target[0]);
        Assert.Same(source[1], target[1]);
        Assert.Equal("Renamed", target[1].Title);
    }

    [Fact]
    public void Apply_grows_the_list_by_appending_the_new_tail()
    {
        var first = Tile("a");
        var target = new List<DeckButton> { first };
        var source = new List<DeckButton> { Tile("a"), Tile("b"), Tile("c") };

        DeckButtonSync.Apply(target, source);

        Assert.Equal(3, target.Count);
        Assert.Same(first, target[0]);
        Assert.Same(source[1], target[1]);
        Assert.Same(source[2], target[2]);
    }

    [Fact]
    public void Apply_shrinks_the_list_by_trimming_the_tail()
    {
        var first = Tile("a");
        var target = new List<DeckButton> { first, Tile("b"), Tile("c") };
        var source = new List<DeckButton> { Tile("a") };

        DeckButtonSync.Apply(target, source);

        var only = Assert.Single(target);
        Assert.Same(first, only);
    }

    [Fact]
    public void Apply_never_clears_the_list()
    {
        var spy = new ClearSpy(new List<DeckButton> { Tile("a"), Tile("b") });

        DeckButtonSync.Apply(spy, [Tile("a"), Tile("c")]);

        Assert.Equal(new[] { "a", "c" }, spy.Select(button => button.Id));
        Assert.Equal(0, spy.ClearCalls);
    }

    /// <summary>Wraps a list and counts Clear calls, so a test can prove Apply never clears the collection.</summary>
    private sealed class ClearSpy(List<DeckButton> inner) : IList<DeckButton>
    {
        public int ClearCalls { get; private set; }

        public DeckButton this[int index]
        {
            get => inner[index];
            set => inner[index] = value;
        }

        public int Count => inner.Count;

        public bool IsReadOnly => false;

        public void Add(DeckButton item) => inner.Add(item);

        public void Clear()
        {
            ClearCalls++;
            inner.Clear();
        }

        public bool Contains(DeckButton item) => inner.Contains(item);

        public void CopyTo(DeckButton[] array, int arrayIndex) => inner.CopyTo(array, arrayIndex);

        public IEnumerator<DeckButton> GetEnumerator() => inner.GetEnumerator();

        public int IndexOf(DeckButton item) => inner.IndexOf(item);

        public void Insert(int index, DeckButton item) => inner.Insert(index, item);

        public bool Remove(DeckButton item) => inner.Remove(item);

        public void RemoveAt(int index) => inner.RemoveAt(index);

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
