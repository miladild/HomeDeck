using HomeDeck.Shared.Models;

namespace HomeDeck.Core.Pages;

/// <summary>
/// The changes the PC editor makes to a page. Tiles are drawn as a flowing grid in row then column
/// order, so every change renumbers the positions in that order.
/// </summary>
public static class DeckEditing
{
    public static Page AddButton(Page page, DeckButton button)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(button);
        return Reflow(page, [.. InOrder(page), button]);
    }

    public static Page RemoveButton(Page page, string buttonId)
    {
        ArgumentNullException.ThrowIfNull(page);
        return Reflow(page, [.. InOrder(page).Where(b => b.Id != buttonId)]);
    }

    /// <summary>
    /// Moves a tile <paramref name="offset"/> places in reading order, stopping at the ends.
    /// Returns <paramref name="page"/> itself when nothing would move.
    /// </summary>
    public static Page MoveButton(Page page, string buttonId, int offset)
    {
        ArgumentNullException.ThrowIfNull(page);
        var buttons = InOrder(page).ToList();
        var from = buttons.FindIndex(b => b.Id == buttonId);
        if (from < 0)
        {
            return page;
        }

        var to = Math.Clamp(from + offset, 0, buttons.Count - 1);
        if (to == from)
        {
            return page;
        }

        var moved = buttons[from];
        buttons.RemoveAt(from);
        buttons.Insert(to, moved);
        return Reflow(page, buttons);
    }

    /// <summary>Removes every action that opens <paramref name="pageId"/>, and the tiles left with nothing to do.</summary>
    public static Page RemoveLinksTo(Page page, string pageId)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (!page.Buttons.Any(b => b.OnPress.Any(a => Opens(a, pageId))))
        {
            return page;
        }

        var buttons = new List<DeckButton>();
        foreach (var button in InOrder(page))
        {
            if (!button.OnPress.Any(a => Opens(a, pageId)))
            {
                buttons.Add(button);
                continue;
            }

            var rest = button.OnPress.Where(a => !Opens(a, pageId)).ToArray();
            if (rest.Length > 0)
            {
                buttons.Add(button with { OnPress = rest });
            }
        }

        return Reflow(page, buttons);
    }

    private static bool Opens(ActionInvocation invocation, string pageId) =>
        invocation.ActionId == "homedeck.page.open"
        && invocation.Parameters.TryGetValue("pageId", out var target)
        && target == pageId;

    private static IEnumerable<DeckButton> InOrder(Page page) =>
        page.Buttons.OrderBy(b => b.Row).ThenBy(b => b.Column);

    private static Page Reflow(Page page, IReadOnlyList<DeckButton> ordered)
    {
        var columns = Math.Max(1, page.Columns);
        var placed = new DeckButton[ordered.Count];
        var (column, row) = (0, 0);
        for (var index = 0; index < ordered.Count; index++)
        {
            var width = Math.Clamp(ordered[index].Span, 1, columns);
            if (column + width > columns)
            {
                (column, row) = (0, row + 1);
            }

            placed[index] = ordered[index] with { Column = column, Row = row };
            column += width;
        }

        var rows = placed.Length == 0 ? page.Rows : Math.Max(page.Rows, row + 1);
        return page with { Rows = rows, Buttons = placed };
    }
}
