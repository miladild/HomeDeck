using System.Text.Json;
using HomeDeck.Core.Pages;
using HomeDeck.Shared.Models;

namespace HomeDeck.Core.Tests;

public sealed class FilePageRepositoryTests : IDisposable
{
    private const string MonitorSetupsAction = "homedeck.view.open.monitorSetups";
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly TempDirectory _dir = new();

    public void Dispose() => _dir.Dispose();

    private string PagesPath => _dir.PathTo("pages.json");

    [Fact]
    public async Task Reads_never_write_when_the_file_is_missing()
    {
        var repo = new FilePageRepository(_dir.Root);

        var active = await repo.GetActiveAsync(Ct);
        await repo.GetAllAsync(Ct);
        await repo.FindButtonAsync("home", "open-pages", Ct);

        Assert.Equal("home", active.Id);
        Assert.False(File.Exists(PagesPath));
        Assert.Empty(Directory.GetFiles(_dir.Root));
    }

    [Fact]
    public async Task Reads_never_write_an_existing_current_file()
    {
        await new FilePageRepository(_dir.Root).SetActiveAsync("pages", Ct);
        var bytes = File.ReadAllBytes(PagesPath);
        var written = File.GetLastWriteTimeUtc(PagesPath);

        var fresh = new FilePageRepository(_dir.Root);
        Assert.Equal("pages", (await fresh.GetActiveAsync(Ct)).Id);
        await fresh.GetAllAsync(Ct);
        await fresh.GetAsync("home", Ct);
        await fresh.FindButtonAsync("home", "open-pages", Ct);

        Assert.Equal(bytes, File.ReadAllBytes(PagesPath));
        Assert.Equal(written, File.GetLastWriteTimeUtc(PagesPath));
    }

    [Fact]
    public async Task Reading_a_legacy_file_does_not_migrate_it_on_disk()
    {
        WriteLegacyFile(LegacyHome(), LegacyPages());
        var original = File.ReadAllBytes(PagesPath);

        var active = await new FilePageRepository(_dir.Root).GetActiveAsync(Ct);

        Assert.Contains(active.Buttons, button => OpensMonitorSetups(button));
        Assert.Equal(original, File.ReadAllBytes(PagesPath));
        Assert.Empty(Directory.GetFiles(_dir.Root, "pages.v1.bak*"));
    }

    [Fact]
    public async Task Migration_adds_the_monitor_tile_once_and_backs_up_the_original()
    {
        WriteLegacyFile(LegacyHome(), LegacyPages());
        var original = File.ReadAllBytes(PagesPath);
        Assert.DoesNotContain("SchemaVersion", File.ReadAllText(PagesPath));

        await new FilePageRepository(_dir.Root).SetActiveAsync("pages", Ct);

        Assert.Equal(original, File.ReadAllBytes(_dir.PathTo("pages.v1.bak.json")));
        Assert.Equal(2, SchemaVersionOnDisk());

        var home = Assert.IsType<Page>(await new FilePageRepository(_dir.Root).GetAsync("home", Ct));
        var tile = Assert.Single(home.Buttons, OpensMonitorSetups);
        Assert.Equal("view-monitor-setups", tile.Id);
        Assert.Equal(2, tile.Column);
        Assert.Equal(0, tile.Row);

        // A later change does not add a second tile.
        await new FilePageRepository(_dir.Root).SetActiveAsync("home", Ct);
        var again = Assert.IsType<Page>(await new FilePageRepository(_dir.Root).GetAsync("home", Ct));
        Assert.Single(again.Buttons, OpensMonitorSetups);
    }

    [Fact]
    public async Task Migration_does_not_add_a_second_tile_when_one_already_opens_the_view()
    {
        var existing = Button("my-setups", 3, 1, MonitorSetupsAction);
        WriteLegacyFile(LegacyHome(existing), LegacyPages());

        await new FilePageRepository(_dir.Root).SetActiveAsync("pages", Ct);

        var home = Assert.IsType<Page>(await new FilePageRepository(_dir.Root).GetAsync("home", Ct));
        var tile = Assert.Single(home.Buttons, OpensMonitorSetups);
        Assert.Equal("my-setups", tile.Id);
        Assert.True(File.Exists(_dir.PathTo("pages.v1.bak.json")));
    }

    [Fact]
    public async Task A_tile_the_user_removed_does_not_come_back_after_migration()
    {
        WriteLegacyFile(LegacyHome(), LegacyPages());
        var repo = new FilePageRepository(_dir.Root);
        var home = Assert.IsType<Page>(await repo.GetAsync("home", Ct));
        Assert.Single(home.Buttons, OpensMonitorSetups);

        var withoutTile = home with { Buttons = home.Buttons.Where(b => !OpensMonitorSetups(b)).ToArray() };
        await repo.SaveAsync(withoutTile, Ct);

        var reloaded = Assert.IsType<Page>(await new FilePageRepository(_dir.Root).GetAsync("home", Ct));
        Assert.DoesNotContain(reloaded.Buttons, OpensMonitorSetups);
    }

    [Fact]
    public async Task Opening_an_unknown_page_throws_and_leaves_the_back_stack_alone()
    {
        var repo = new FilePageRepository(_dir.Root);
        await repo.OpenPageAsync("pages", Ct);
        Assert.Equal("pages", (await repo.GetActiveAsync(Ct)).Id);

        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.OpenPageAsync("missing", Ct));

        Assert.Equal("pages", (await repo.GetActiveAsync(Ct)).Id);
        Assert.True(await repo.GoBackAsync(Ct));
        Assert.Equal("home", (await repo.GetActiveAsync(Ct)).Id);
        Assert.False(await repo.GoBackAsync(Ct));
    }

    [Fact]
    public async Task Back_from_a_sub_page_with_no_history_goes_home_then_stops()
    {
        // A restart keeps the active page but not the back stack.
        await new FilePageRepository(_dir.Root).SetActiveAsync("pages", Ct);
        var repo = new FilePageRepository(_dir.Root);

        Assert.True(await repo.GoBackAsync(Ct));
        Assert.Equal("home", (await repo.GetActiveAsync(Ct)).Id);
        Assert.Equal("home", (await new FilePageRepository(_dir.Root).GetActiveAsync(Ct)).Id);

        Assert.False(await repo.GoBackAsync(Ct));
        Assert.Equal("home", (await repo.GetActiveAsync(Ct)).Id);
    }

    [Fact]
    public async Task The_active_page_survives_a_restart()
    {
        await new FilePageRepository(_dir.Root).SetActiveAsync("settings", Ct);

        Assert.Equal("settings", (await new FilePageRepository(_dir.Root).GetActiveAsync(Ct)).Id);
    }

    [Fact]
    public async Task A_corrupt_file_falls_back_to_the_seed_and_keeps_a_copy()
    {
        File.WriteAllText(PagesPath, "{ broken");

        var active = await new FilePageRepository(_dir.Root).GetActiveAsync(Ct);

        Assert.Equal("home", active.Id);
        Assert.Equal("{ broken", File.ReadAllText(PagesPath));
        var copy = Assert.Single(Directory.GetFiles(_dir.Root, "pages.json.corrupt-*"));
        Assert.Equal("{ broken", File.ReadAllText(copy));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{\"ActivePageId\":\"home\",\"Pages\":null}")]
    [InlineData("{\"ActivePageId\":\"home\",\"Pages\":[]}")]
    public async Task Wrong_shape_files_fall_back_to_the_seed_and_keep_a_copy(string content)
    {
        File.WriteAllText(PagesPath, content);
        var repo = new FilePageRepository(_dir.Root);

        var pages = await repo.GetAllAsync(Ct);

        Assert.Equal(3, pages.Count);
        Assert.Equal("home", (await repo.GetActiveAsync(Ct)).Id);
        Assert.Single(Directory.GetFiles(_dir.Root, "pages.json.corrupt-*"));
        Assert.Equal(content, File.ReadAllText(PagesPath));
    }

    [Fact]
    public async Task Saving_an_incomplete_page_is_rejected_and_nothing_is_written()
    {
        var repo = new FilePageRepository(_dir.Root);

        await Assert.ThrowsAsync<ArgumentException>(() => repo.SaveAsync(new Page("broken", "Broken", 0, 4, []), Ct));

        Assert.False(File.Exists(PagesPath));
    }

    [Fact]
    public async Task The_seed_home_page_has_the_monitor_setups_tile_and_the_lock_and_desktop_tiles()
    {
        var home = Assert.IsType<Page>(await new FilePageRepository(_dir.Root).GetAsync("home", Ct));

        Assert.Single(home.Buttons, OpensMonitorSetups);
        Assert.Contains(home.Buttons, b => b.OnPress.Any(i => i.ActionId == "homedeck.keyboard.hotkey"
            && i.Parameters["hotkey"] == "Win+L"));
        Assert.Contains(home.Buttons, b => b.OnPress.Any(i => i.ActionId == "homedeck.keyboard.hotkey"
            && i.Parameters["hotkey"] == "Win+D"));
    }

    private static bool OpensMonitorSetups(DeckButton button) =>
        button.OnPress.Any(invocation => invocation.ActionId == MonitorSetupsAction);

    private static DeckButton Button(string id, int column, int row, string actionId, string? pageId = null)
    {
        var parameters = new Dictionary<string, string?>();
        if (pageId is not null)
        {
            parameters["pageId"] = pageId;
        }

        return new DeckButton(id, column, row, id, "icon", "#000000", null, Array.Empty<ButtonState>(),
            [new ActionInvocation(actionId, parameters)]);
    }

    /// <summary>The home page as the original build seeded it: two tiles in the top row.</summary>
    private static Page LegacyHome(params DeckButton[] extra) => new("home", "Home", 4, 4,
        [
            Button("open-pages", 0, 0, "homedeck.page.open", "pages"),
            Button("open-settings", 1, 0, "homedeck.page.open", "settings"),
            .. extra,
        ]);

    private static Page[] LegacyPages() =>
    [
        new Page("pages", "Pages", 4, 4, [Button("back-home", 0, 0, "homedeck.page.back")]),
        new Page("settings", "Settings", 4, 4, [Button("back-home-2", 0, 0, "homedeck.page.back")]),
    ];

    /// <summary>Writes the file shape the original build saved: PascalCase names and no SchemaVersion.</summary>
    private void WriteLegacyFile(Page home, Page[] others)
    {
        var pages = new[] { home }.Concat(others).ToArray();
        File.WriteAllText(PagesPath, JsonSerializer.Serialize(new { ActivePageId = "home", Pages = pages }, new JsonSerializerOptions { WriteIndented = true }));
    }

    private int SchemaVersionOnDisk()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(PagesPath));
        return document.RootElement.GetProperty("SchemaVersion").GetInt32();
    }
}
