using System.Collections.Concurrent;
using HomeDeck.Shared.Models;

namespace HomeDeck.Core.Pages;

public sealed class InMemoryPageRepository : IPageRepository
{
    private readonly ConcurrentDictionary<string, Page> _pages = new(StringComparer.Ordinal);
    private string _activePageId;

    public InMemoryPageRepository(Page seed)
    {
        ArgumentNullException.ThrowIfNull(seed);
        _pages[seed.Id] = seed;
        _activePageId = seed.Id;
    }

    public Task<Page?> GetAsync(string pageId, CancellationToken cancellationToken)
        => Task.FromResult(_pages.TryGetValue(pageId, out var page) ? page : null);

    public Task<Page> GetActiveAsync(CancellationToken cancellationToken)
        => Task.FromResult(_pages[_activePageId]);

    public Task<IReadOnlyList<Page>> GetAllAsync(CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<Page>>(_pages.Values.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToArray());

    public Task SetActiveAsync(string pageId, CancellationToken cancellationToken)
    {
        if (!_pages.ContainsKey(pageId))
            throw new InvalidOperationException($"Page not found: {pageId}");
        _activePageId = pageId;
        return Task.CompletedTask;
    }

    public Task<DeckButton?> FindButtonAsync(string pageId, string buttonId, CancellationToken cancellationToken)
    {
        if (!_pages.TryGetValue(pageId, out var page))
        {
            return Task.FromResult<DeckButton?>(null);
        }
        var button = page.Buttons.FirstOrDefault(b => b.Id == buttonId);
        return Task.FromResult(button);
    }

    public Task SaveAsync(Page page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        _pages[page.Id] = page;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(string pageId, CancellationToken cancellationToken)
    {
        if (pageId == "home" || _pages.Count <= 1)
            throw new InvalidOperationException("The home page cannot be deleted.");
        if (!_pages.TryRemove(pageId, out _))
            throw new InvalidOperationException($"Page not found: {pageId}");

        foreach (var (id, page) in _pages)
            _pages[id] = DeckEditing.RemoveLinksTo(page, pageId);
        if (_activePageId == pageId)
            _activePageId = _pages.ContainsKey("home") ? "home" : _pages.Keys.First();
        return Task.CompletedTask;
    }
}
