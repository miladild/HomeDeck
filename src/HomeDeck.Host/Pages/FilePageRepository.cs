using System.Text.Json;
using HomeDeck.Core.Pages;
using HomeDeck.Shared.Models;
using DeckPage = HomeDeck.Shared.Models.Page;

namespace HomeDeck.Host.Pages;

public sealed class FilePageRepository : IPageRepository, IPageNavigationStack
{
    private readonly string _path;
    private readonly object _gate = new();
    private PersistedDeck? _cache;
    private readonly Stack<string> _backStack = new();

    public FilePageRepository()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HomeDeck");
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, "pages.json");
    }

    public Task<DeckPage?> GetAsync(string pageId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var data = LoadUnsafe();
            return Task.FromResult(data.Pages.FirstOrDefault(p => string.Equals(p.Id, pageId, StringComparison.Ordinal)));
        }
    }

    public Task<IReadOnlyList<DeckPage>> GetAllAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var data = LoadUnsafe();
            return Task.FromResult<IReadOnlyList<DeckPage>>(data.Pages.ToArray());
        }
    }

    public Task<DeckPage> GetActiveAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var data = LoadUnsafe();
            var page = data.Pages.FirstOrDefault(p => p.Id == data.ActivePageId) ?? data.Pages[0];
            data.ActivePageId = page.Id;
            SaveUnsafe(data);
            return Task.FromResult(page);
        }
    }

    public Task SetActiveAsync(string pageId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var data = LoadUnsafe();
            if (!data.Pages.Any(p => p.Id == pageId))
                throw new InvalidOperationException($"Page not found: {pageId}");
            data.ActivePageId = pageId;
            SaveUnsafe(data);
        }
        return Task.CompletedTask;
    }

    public Task<DeckButton?> FindButtonAsync(string pageId, string buttonId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var data = LoadUnsafe();
            var page = data.Pages.FirstOrDefault(p => p.Id == pageId);
            return Task.FromResult(page?.Buttons.FirstOrDefault(b => b.Id == buttonId));
        }
    }

    public Task SaveAsync(DeckPage page, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var data = LoadUnsafe();
            var idx = data.Pages.FindIndex(p => p.Id == page.Id);
            if (idx >= 0) data.Pages[idx] = page;
            else data.Pages.Add(page);
            SaveUnsafe(data);
        }
        return Task.CompletedTask;
    }

    public async Task OpenPageAsync(string pageId, CancellationToken cancellationToken)
    {
        var current = await GetActiveAsync(cancellationToken).ConfigureAwait(false);
        _backStack.Push(current.Id);
        await SetActiveAsync(pageId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> GoBackAsync(CancellationToken cancellationToken)
    {
        if (_backStack.Count == 0) return false;
        var target = _backStack.Pop();
        await SetActiveAsync(target, cancellationToken).ConfigureAwait(false);
        return true;
    }

    private PersistedDeck LoadUnsafe()
    {
        if (_cache is not null) return _cache;
        if (!File.Exists(_path))
        {
            _cache = Seed();
            SaveUnsafe(_cache);
            return _cache;
        }
        try
        {
            var json = File.ReadAllText(_path);
            _cache = JsonSerializer.Deserialize<PersistedDeck>(json) ?? Seed();
        }
        catch
        {
            _cache = Seed();
        }
        if (_cache.Pages.Count == 0) _cache = Seed();
        if (!_cache.Pages.Any(p => p.Id == _cache.ActivePageId))
            _cache.ActivePageId = _cache.Pages[0].Id;
        return _cache;
    }

    private void SaveUnsafe(PersistedDeck data)
    {
        _cache = data;
        var json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(_path, json);
    }

    private static PersistedDeck Seed()
    {
        var homeId = "home";
        var pagesId = "pages";
        var settingsId = "settings";
        var home = new DeckPage(homeId, "Home", 4, 4, new[]
        {
            NewButton("open-pages", 0, 0, "Pages", "📄", "#0078D4", "homedeck.page.open", ("pageId", pagesId)),
            NewButton("open-settings", 1, 0, "Settings", "⚙", "#605E5C", "homedeck.page.open", ("pageId", settingsId)),
        });
        var pages = new DeckPage(pagesId, "Pages", 4, 4, new[]
        {
            NewButton("back-home", 0, 0, "Back", "↩", "#605E5C", "homedeck.page.back", default),
        });
        var settings = new DeckPage(settingsId, "Settings", 4, 4, new[]
        {
            NewButton("back-home-2", 0, 0, "Back", "↩", "#605E5C", "homedeck.page.back", default),
        });
        return new PersistedDeck { ActivePageId = homeId, Pages = new() { home, pages, settings } };
    }

    private static DeckButton NewButton(string id, int col, int row, string title, string icon, string color, string actionId, (string Key, string Value)? param)
    {
        var dict = new Dictionary<string, string?>();
        if (param is { } p) dict[p.Key] = p.Value;
        return new DeckButton(id, col, row, title, icon, color, null, Array.Empty<ButtonState>(),
            new[] { new ActionInvocation(actionId, dict) });
    }

    private sealed class PersistedDeck
    {
        public string ActivePageId { get; set; } = "home";
        public List<DeckPage> Pages { get; set; } = new();
    }
}

