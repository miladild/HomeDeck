using HomeDeck.Shared.Models;

namespace HomeDeck.Core.Pages;

/// <summary>
/// The copy of a page that is sent to phones. Action parameters can hold PC paths and user names, and the
/// connection is not encrypted, so only what a phone draws or navigates by is copied. New fields on
/// <see cref="DeckButton"/> stay on the PC until they are added here.
/// </summary>
public static class PhonePage
{
    private const string OpenPageAction = "homedeck.page.open";
    private const string PageIdParameter = "pageId";

    /// <summary>A new page for the wire; <paramref name="page"/> is not changed.</summary>
    public static Page From(Page page)
    {
        ArgumentNullException.ThrowIfNull(page);
        return new Page(page.Id, page.Name, page.Columns, page.Rows, page.Buttons.Select(Tile).ToArray());
    }

    // Titles and icons are shown on the phone, so they go as written.
    private static DeckButton Tile(DeckButton button) =>
        new(
            button.Id,
            button.Column,
            button.Row,
            button.Title,
            button.Icon,
            button.Color,
            CurrentStateId: null,
            States: [],
            OnPress: button.OnPress.Select(Invocation).ToArray())
        {
            Kind = button.Kind,
            State = button.State,
            Value = button.Value,
            Destructive = button.Destructive,
            ConfirmBeforeRun = button.ConfirmBeforeRun,
            Span = button.Span,
        };

    // The action id and, for a tile that opens a page, the target: the phone's Back gesture looks for both.
    private static ActionInvocation Invocation(ActionInvocation invocation)
    {
        var parameters = new Dictionary<string, string?>();
        if (invocation.ActionId == OpenPageAction
            && invocation.Parameters.TryGetValue(PageIdParameter, out var pageId))
        {
            parameters[PageIdParameter] = pageId;
        }

        return new ActionInvocation(invocation.ActionId, parameters);
    }
}
