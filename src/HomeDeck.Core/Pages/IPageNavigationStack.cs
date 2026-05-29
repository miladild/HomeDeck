namespace HomeDeck.Core.Pages;

public interface IPageNavigationStack
{
    Task OpenPageAsync(string pageId, CancellationToken cancellationToken);
    Task<bool> GoBackAsync(CancellationToken cancellationToken);
}

