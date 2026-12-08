using System.Globalization;
using HomeDeck.Core.Persistence;
using HomeDeck.Shared.Models;

namespace HomeDeck.Core.Pages;

/// <summary>
/// Deck pages stored as <c>pages.json</c> in one directory. Reads never write. A schema 1 file gets the
/// monitor setups tile added in memory; the first change then copies the original to
/// <c>pages.v1.bak.json</c> and saves the migrated file, so a tile the user removes never returns.
/// </summary>
public sealed class FilePageRepository : IPageRepository, IPageNavigationStack
{
    private const int CurrentSchemaVersion = 2;
    private const string HomePageId = "home";
    private const string MonitorSetupsAction = "homedeck.view.open.monitorSetups";
    private const string MonitorSetupsTileId = "view-monitor-setups";
    private const int SeedColumns = 4;
    private const int SeedRows = 4;

    private readonly string _directory;
    private readonly string _path;
    private readonly object _gate = new();
    private readonly Stack<string> _backStack = new();
    private PersistedDeck? _deck;
    private bool _legacyOriginalOnDisk;

    public FilePageRepository(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        _directory = directory;
        _path = Path.Combine(directory, "pages.json");
    }

    public Task<Page?> GetAsync(string pageId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return Task.FromResult(LoadedDeck().Pages.FirstOrDefault(p => p.Id == pageId));
        }
    }

    public Task<IReadOnlyList<Page>> GetAllAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<Page>>(LoadedDeck().Pages.ToArray());
        }
    }

    public Task<Page> GetActiveAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return Task.FromResult(ActivePage(LoadedDeck()));
        }
    }

    public Task SetActiveAsync(string pageId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var current = LoadedDeck();
            if (!current.Pages.Any(p => p.Id == pageId))
            {
                throw new InvalidOperationException($"Page not found: {pageId}");
            }

            if (current.ActivePageId != pageId)
            {
                Commit(ActivateInCopy(current, pageId));
            }
        }

        return Task.CompletedTask;
    }

    public Task<DeckButton?> FindButtonAsync(string pageId, string buttonId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var page = LoadedDeck().Pages.FirstOrDefault(p => p.Id == pageId);
            return Task.FromResult(page?.Buttons.FirstOrDefault(b => b.Id == buttonId));
        }
    }

    public Task SaveAsync(Page page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (!IsUsablePage(page))
        {
            throw new ArgumentException("The page needs an id, a grid, and complete tiles.", nameof(page));
        }

        lock (_gate)
        {
            var next = Copy(LoadedDeck());
            var index = next.Pages.FindIndex(p => p.Id == page.Id);
            if (index >= 0)
            {
                next.Pages[index] = page;
            }
            else
            {
                next.Pages.Add(page);
            }

            Commit(next);
        }

        return Task.CompletedTask;
    }

    public Task OpenPageAsync(string pageId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var current = LoadedDeck();

            // Validate before the back stack changes, so a bad id leaves navigation untouched.
            if (!current.Pages.Any(p => p.Id == pageId))
            {
                throw new InvalidOperationException($"Page not found: {pageId}");
            }

            if (current.ActivePageId == pageId)
            {
                return Task.CompletedTask;
            }

            Commit(ActivateInCopy(current, pageId));
            _backStack.Push(current.ActivePageId);
        }

        return Task.CompletedTask;
    }

    public Task<bool> GoBackAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var current = LoadedDeck();
            while (_backStack.Count > 0)
            {
                var candidate = _backStack.Peek();
                if (!current.Pages.Any(p => p.Id == candidate))
                {
                    // The page was removed since it was pushed; skip it.
                    _backStack.Pop();
                    continue;
                }

                Commit(ActivateInCopy(current, candidate));
                _backStack.Pop();
                return Task.FromResult(true);
            }

            // No page left to go back to, for example after a restart on a sub-page: home is the way back.
            if (current.ActivePageId == HomePageId || !current.Pages.Any(p => p.Id == HomePageId))
            {
                return Task.FromResult(false);
            }

            Commit(ActivateInCopy(current, HomePageId));
            return Task.FromResult(true);
        }
    }

    /// <summary>Loads the file once, on first use. Nothing is written here.</summary>
    private PersistedDeck LoadedDeck()
    {
        if (_deck is not null)
        {
            return _deck;
        }

        var deck = JsonFile.Load<PersistedDeck>(_path, Seed, IsUsable);
        if (deck.SchemaVersion < CurrentSchemaVersion)
        {
            // Only a file on disk can be below the current version (the seed is always current).
            AddMonitorSetupsTile(deck);
            deck.SchemaVersion = CurrentSchemaVersion;
            _legacyOriginalOnDisk = true;
        }

        if (!deck.Pages.Any(p => p.Id == deck.ActivePageId))
        {
            deck.ActivePageId = deck.Pages[0].Id;
        }

        _deck = deck;
        return deck;
    }

    /// <summary>Saves <paramref name="next"/> and only then makes it the current state.</summary>
    private void Commit(PersistedDeck next)
    {
        if (_legacyOriginalOnDisk)
        {
            BackUpLegacyFile();
        }

        JsonFile.Save(_path, next);
        _deck = next;
    }

    private void BackUpLegacyFile()
    {
        var backup = Path.Combine(_directory, "pages.v1.bak.json");
        if (File.Exists(backup))
        {
            // An earlier migration already left a backup; keep both rather than overwrite it.
            var stamp = DateTime.Now.ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture);
            backup = Path.Combine(_directory, $"pages.v1.bak-{stamp}.json");
        }

        File.Copy(_path, backup);
        _legacyOriginalOnDisk = false;
    }

    private static PersistedDeck ActivateInCopy(PersistedDeck current, string pageId)
    {
        var next = Copy(current);
        next.ActivePageId = pageId;
        return next;
    }

    private static PersistedDeck Copy(PersistedDeck source) => new()
    {
        SchemaVersion = source.SchemaVersion,
        ActivePageId = source.ActivePageId,
        Pages = [.. source.Pages],
    };

    private static Page ActivePage(PersistedDeck deck) =>
        deck.Pages.FirstOrDefault(p => p.Id == deck.ActivePageId) ?? deck.Pages[0];

    private static void AddMonitorSetupsTile(PersistedDeck deck)
    {
        if (deck.Pages.Any(page => page.Buttons.Any(OpensMonitorSetups)))
        {
            return;
        }

        var index = Math.Max(0, deck.Pages.FindIndex(p => p.Id == HomePageId));
        var home = deck.Pages[index];
        var (column, row) = FirstFreeSlot(home);
        var tile = NewButton(
            UniqueButtonId(home, MonitorSetupsTileId),
            column,
            row,
            "Monitor setups",
            "🖥",
            "#0078D4",
            MonitorSetupsAction);

        deck.Pages[index] = home with
        {
            Rows = Math.Max(home.Rows, row + 1),
            Buttons = [.. home.Buttons, tile],
        };
    }

    private static bool OpensMonitorSetups(DeckButton button) =>
        button.OnPress.Any(invocation => string.Equals(invocation.ActionId, MonitorSetupsAction, StringComparison.Ordinal))
        || (button.Children?.Any(OpensMonitorSetups) ?? false);

    /// <summary>First empty cell in reading order. If the grid is full, a new row is started instead of dropping the tile.</summary>
    private static (int Column, int Row) FirstFreeSlot(Page page)
    {
        var taken = new HashSet<(int Column, int Row)>();
        foreach (var button in page.Buttons)
        {
            for (var column = button.Column; column < button.Column + Math.Max(1, button.Span); column++)
            {
                taken.Add((column, button.Row));
            }
        }

        for (var row = 0; row < page.Rows; row++)
        {
            for (var column = 0; column < page.Columns; column++)
            {
                if (!taken.Contains((column, row)))
                {
                    return (column, row);
                }
            }
        }

        return (0, page.Rows);
    }

    private static string UniqueButtonId(Page page, string preferred)
    {
        var id = preferred;
        for (var n = 2; page.Buttons.Any(b => b.Id == id); n++)
        {
            id = $"{preferred}-{n}";
        }

        return id;
    }

    private static PersistedDeck Seed() => new()
    {
        SchemaVersion = CurrentSchemaVersion,
        ActivePageId = HomePageId,
        Pages =
        [
            new Page(HomePageId, "Home", SeedColumns, SeedRows,
            [
                NewButton("open-pages", 0, 0, "Pages", "📄", "#0078D4", "homedeck.page.open", ("pageId", "pages")),
                NewButton("open-settings", 1, 0, "Settings", "⚙", "#605E5C", "homedeck.page.open", ("pageId", "settings")),
                NewButton(MonitorSetupsTileId, 2, 0, "Monitor setups", "🖥", "#0078D4", MonitorSetupsAction),
                NewButton("hotkey-WinL", 3, 0, "Lock PC", "🔒", "#5B5FC7", "homedeck.keyboard.hotkey", ("hotkey", "Win+L")),
                NewButton("hotkey-WinD", 0, 1, "Show desktop", "🗔", "#107C10", "homedeck.keyboard.hotkey", ("hotkey", "Win+D")),
            ]),
            new Page("pages", "Pages", SeedColumns, SeedRows,
            [
                NewButton("back-home", 0, 0, "Back", "↩", "#605E5C", "homedeck.page.back"),
            ]),
            new Page("settings", "Settings", SeedColumns, SeedRows,
            [
                NewButton("back-home-2", 0, 0, "Back", "↩", "#605E5C", "homedeck.page.back"),
            ]),
        ],
    };

    private static DeckButton NewButton(
        string id,
        int column,
        int row,
        string title,
        string icon,
        string color,
        string actionId,
        (string Key, string Value)? parameter = null)
    {
        var parameters = new Dictionary<string, string?>();
        if (parameter is { } p)
        {
            parameters[p.Key] = p.Value;
        }

        return new DeckButton(
            id,
            column,
            row,
            title,
            icon,
            color,
            null,
            Array.Empty<ButtonState>(),
            [new ActionInvocation(actionId, parameters)]);
    }

    /// <summary>
    /// A file is usable only if the deck can be drawn and pressed without null checks failing later.
    /// Anything else is the wrong shape and is kept as a corrupt copy before the seed is used.
    /// </summary>
    private static bool IsUsable(PersistedDeck deck) =>
        deck.Pages is { Count: > 0 } pages && pages.All(IsUsablePage);

    private static bool IsUsablePage(Page? page) =>
        page is not null
        && !string.IsNullOrEmpty(page.Id)
        && page.Columns > 0
        && page.Rows > 0
        && page.Buttons is not null
        && page.Buttons.All(IsUsableButton);

    private static bool IsUsableButton(DeckButton? button) =>
        button is not null
        && !string.IsNullOrEmpty(button.Id)
        && button.States is not null
        && button.States.All(state => state is not null)
        && button.OnPress is not null
        && button.OnPress.All(invocation =>
            invocation is not null && !string.IsNullOrEmpty(invocation.ActionId) && invocation.Parameters is not null)
        && (button.Children?.All(IsUsableButton) ?? true);

    private sealed class PersistedDeck
    {
        // A file without SchemaVersion is the original format, which is version 1.
        public int SchemaVersion { get; set; } = 1;
        public string ActivePageId { get; set; } = HomePageId;
        public List<Page> Pages { get; set; } = [];
    }
}
