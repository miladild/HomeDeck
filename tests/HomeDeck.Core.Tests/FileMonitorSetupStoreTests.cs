using HomeDeck.Core.Devices.Display;

namespace HomeDeck.Core.Tests;

public sealed class FileMonitorSetupStoreTests : IDisposable
{
    private readonly TempDirectory _dir = new();

    public void Dispose() => _dir.Dispose();

    private string SetupsPath => _dir.PathTo("monitor-setups.json");

    [Fact]
    public void Reading_a_missing_file_returns_nothing_and_writes_nothing()
    {
        var store = new FileMonitorSetupStore(_dir.Root);

        Assert.Empty(store.GetAll());
        Assert.Null(store.GetAlias("DISPLAY1"));
        Assert.Empty(store.GetAllAliases());
        Assert.False(File.Exists(SetupsPath));
    }

    [Fact]
    public void A_legacy_bare_array_of_setups_still_loads()
    {
        WriteLegacyArray();

        var store = new FileMonitorSetupStore(_dir.Root);

        var setup = Assert.Single(store.GetAll());
        Assert.Equal("Desk", setup.Name);
        Assert.Equal(2, setup.Entries.Count);
        Assert.Empty(Directory.GetFiles(_dir.Root, "*.corrupt-*"));
    }

    [Fact]
    public void A_legacy_array_is_rewritten_in_the_current_shape_on_the_next_change_and_keeps_its_setups()
    {
        WriteLegacyArray();

        new FileMonitorSetupStore(_dir.Root).SaveCurrent("Laptop", Monitors());

        var reloaded = new FileMonitorSetupStore(_dir.Root).GetAll();
        Assert.Equal(new[] { "Desk", "Laptop" }, reloaded.Select(s => s.Name));
        Assert.Contains("\"Setups\"", File.ReadAllText(SetupsPath));
    }

    [Fact]
    public void Aliases_stay_case_insensitive_after_load()
    {
        File.WriteAllText(SetupsPath, """{ "Setups": [], "MonitorAliases": { "DISPLAY1": "Left panel" } }""");

        var store = new FileMonitorSetupStore(_dir.Root);

        Assert.Equal("Left panel", store.GetAlias("display1"));
        Assert.Equal("Left panel", store.GetAllAliases()["display1"]);
    }

    [Fact]
    public void Setting_an_alias_with_different_case_replaces_the_existing_one()
    {
        File.WriteAllText(SetupsPath, """{ "Setups": [], "MonitorAliases": { "DISPLAY1": "Left panel" } }""");
        var store = new FileMonitorSetupStore(_dir.Root);

        store.SetAlias("display1", "Main");

        var alias = Assert.Single(store.GetAllAliases());
        Assert.Equal("Main", alias.Value);
        Assert.Equal("Main", new FileMonitorSetupStore(_dir.Root).GetAlias("DISPLAY1"));
    }

    [Fact]
    public void Save_current_uses_default_names_and_appends()
    {
        var store = new FileMonitorSetupStore(_dir.Root);

        var first = store.SaveCurrent(null, Monitors());
        var second = store.SaveCurrent("  Work  ", Monitors());

        Assert.Equal("Profile 1", first.Name);
        Assert.Equal("Work", second.Name);
        Assert.Equal(2, store.GetAll().Count);
        Assert.Equal(first.Id, store.GetById(first.Id)?.Id);
    }

    [Fact]
    public void Save_current_keeps_each_monitor_id()
    {
        const string id = @"\\?\DISPLAY#AAA0001#0&test&0&UID1#{class}";
        var monitors = Monitors();

        new FileMonitorSetupStore(_dir.Root).SaveCurrent("Desk", [monitors[0] with { MonitorId = id }, monitors[1]]);

        var entries = Assert.Single(new FileMonitorSetupStore(_dir.Root).GetAll()).Entries;
        Assert.Equal(new[] { id, null }, entries.Select(e => e.MonitorId));
    }

    [Fact]
    public void Entries_saved_without_a_monitor_id_load_and_are_rewritten_without_one()
    {
        WriteLegacyArray();
        var store = new FileMonitorSetupStore(_dir.Root);
        Assert.All(Assert.Single(store.GetAll()).Entries, e => Assert.Null(e.MonitorId));

        store.Rename("legacy1", "Office");

        Assert.DoesNotContain("MonitorId", File.ReadAllText(SetupsPath));
    }

    [Fact]
    public async Task Overlapping_saves_get_distinct_default_names()
    {
        var store = new FileMonitorSetupStore(_dir.Root);
        var monitors = Monitors();

        var saves = Enumerable.Range(0, 12)
            .Select(_ => Task.Run(() => store.SaveCurrent(null, monitors)))
            .ToArray();
        await Task.WhenAll(saves);

        var names = store.GetAll().Select(s => s.Name).ToArray();
        Assert.Equal(12, names.Length);
        Assert.Equal(12, names.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void A_corrupt_file_is_kept_and_the_store_starts_empty()
    {
        File.WriteAllText(SetupsPath, "{ nope");

        var store = new FileMonitorSetupStore(_dir.Root);

        Assert.Empty(store.GetAll());
        Assert.Single(Directory.GetFiles(_dir.Root, "monitor-setups.json.corrupt-*"));
    }

    private void WriteLegacyArray() =>
        File.WriteAllText(SetupsPath, """
            [
              {
                "Id": "legacy1",
                "Name": "Desk",
                "CreatedAtUtc": "2026-11-01T09:00:00+00:00",
                "Entries": [
                  { "DeviceName": "DISPLAY1", "IsEnabled": true },
                  { "DeviceName": "DISPLAY2", "IsEnabled": false }
                ]
              }
            ]
            """);

    private static IReadOnlyList<MonitorInfo> Monitors() =>
    [
        new MonitorInfo("DISPLAY1", "Contoso Pro 27", true, true, 2560, 1440, 1, "HDMI"),
        new MonitorInfo("DISPLAY2", "Generic PnP Monitor", false, false, 1920, 1080, 2, null),
    ];
}
