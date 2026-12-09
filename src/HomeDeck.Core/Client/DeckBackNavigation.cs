using HomeDeck.Shared.Models;

namespace HomeDeck.Core.Client;

/// <summary>Finds the tile that a system Back gesture should press, so Back does what the on-screen tile does.</summary>
public static class DeckBackNavigation
{
    private const string HomePageId = "home";

    /// <summary>
    /// The tile that leaves <paramref name="pageId"/>, or null on the home page and on a page with no way back.
    /// Only a tile whose single action navigates qualifies, so Back never runs anything else on the PC.
    /// </summary>
    public static DeckButton? FindBackButton(string? pageId, IEnumerable<DeckButton> buttons)
    {
        ArgumentNullException.ThrowIfNull(buttons);
        if (pageId is null or HomePageId)
        {
            return null;
        }

        var candidates = buttons.Where(b => b.OnPress.Count == 1).ToList();
        return candidates.FirstOrDefault(b => b.OnPress[0].ActionId is "homedeck.page.back" or "homedeck.view.open.home")
            ?? candidates.FirstOrDefault(OpensHome);
    }

    private static bool OpensHome(DeckButton button) =>
        button.OnPress[0] is { ActionId: "homedeck.page.open" } open
        && open.Parameters.TryGetValue("pageId", out var target)
        && target == HomePageId;
}
