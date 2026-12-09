using HomeDeck.Shared.Models;

namespace HomeDeck.Core.Pages;

/// <summary>
/// Storage for deck pages. The MVP uses an in-memory implementation seeded
/// with a sample page; later this can be backed by JSON on disk.
/// </summary>
public interface IPageRepository
{
    Task<Page?> GetAsync(string pageId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Page>> GetAllAsync(CancellationToken cancellationToken);
    Task<Page> GetActiveAsync(CancellationToken cancellationToken);
    Task SetActiveAsync(string pageId, CancellationToken cancellationToken);
    Task<DeckButton?> FindButtonAsync(string pageId, string buttonId, CancellationToken cancellationToken);
    Task SaveAsync(Page page, CancellationToken cancellationToken);

    /// <summary>Removes a page and the tiles that open it. The home page and the last page cannot be removed.</summary>
    Task DeleteAsync(string pageId, CancellationToken cancellationToken);
}
