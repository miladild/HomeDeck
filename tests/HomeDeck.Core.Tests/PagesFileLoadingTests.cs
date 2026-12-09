using HomeDeck.Core.Pages;
using HomeDeck.Shared.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace HomeDeck.Core.Tests;

/// <summary>Optional lists missing from pages.json, unusable files, and the load warning.</summary>
public sealed class PagesFileLoadingTests : IDisposable
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    // Two tiles: the first has no "States", the second has neither "States" nor "OnPress".
    private const string LenientFile =
        """
        {"SchemaVersion":2,"ActivePageId":"desk","Pages":[
          {"Id":"desk","Name":"Desk","Columns":4,"Rows":4,"Buttons":[
            {"Id":"lock","Column":0,"Row":0,"Title":"Lock PC","Icon":"🔒","Color":"#5B5FC7",
             "OnPress":[{"ActionId":"homedeck.keyboard.hotkey","Parameters":{"hotkey":"Win+L"}}]},
            {"Id":"bare","Column":1,"Row":0,"Title":"Bare"}
          ]}
        ]}
        """;

    private readonly TempDirectory _dir = new();

    public void Dispose() => _dir.Dispose();

    private string PagesPath => _dir.PathTo("pages.json");

    private void WritePages(string json) => File.WriteAllText(PagesPath, json);

    private string[] CorruptCopies() => Directory.GetFiles(_dir.Root, "pages.json.corrupt-*");

    [Fact]
    public async Task Tiles_without_States_or_OnPress_load_as_empty_lists()
    {
        WritePages(LenientFile);
        var repo = new FilePageRepository(_dir.Root);

        var desk = Assert.Single(await repo.GetAllAsync(Ct), p => p.Id == "desk");

        Assert.Equal("Desk", desk.Name);
        Assert.Equal(2, desk.Buttons.Count);
        var bare = desk.Buttons.Single(b => b.Id == "bare");
        Assert.Empty(bare.States);
        Assert.Empty(bare.OnPress);
        Assert.Equal("Bare", bare.Title);
        Assert.Empty(desk.Buttons.Single(b => b.Id == "lock").States);
    }

    [Fact]
    public async Task A_file_with_missing_optional_lists_is_used_not_replaced_and_not_copied()
    {
        WritePages(LenientFile);
        var original = File.ReadAllBytes(PagesPath);
        var repo = new FilePageRepository(_dir.Root);

        Assert.Equal("desk", (await repo.GetActiveAsync(Ct)).Id);
        Assert.Null(repo.LoadWarning);
        Assert.Empty(CorruptCopies());
        Assert.Equal(original, File.ReadAllBytes(PagesPath));
    }

    [Fact]
    public async Task Invocations_without_Parameters_load_with_an_empty_parameter_bag()
    {
        WritePages("""
            {"SchemaVersion":2,"ActivePageId":"home","Pages":[
              {"Id":"home","Name":"Home","Columns":2,"Rows":1,"Buttons":[
                {"Id":"b","Column":0,"Row":0,"Title":"B","OnPress":[{"ActionId":"homedeck.page.back"}]}
              ]}
            ]}
            """);

        var button = await new FilePageRepository(_dir.Root).FindButtonAsync("home", "b", Ct);

        var invocation = Assert.Single(button!.OnPress);
        Assert.Equal("homedeck.page.back", invocation.ActionId);
        Assert.Empty(invocation.Parameters);
    }

    [Fact]
    public async Task Invalid_JSON_is_kept_as_a_copy_defaults_load_and_a_warning_names_the_copy()
    {
        WritePages("{ this is not json");

        var repo = new FilePageRepository(_dir.Root);
        var active = await repo.GetActiveAsync(Ct);

        Assert.Equal("home", active.Id);
        var copy = Assert.Single(CorruptCopies());
        Assert.True(File.Exists(PagesPath));
        var warning = repo.LoadWarning;
        Assert.NotNull(warning);
        Assert.Contains(Path.GetFileName(copy), warning);
        Assert.Contains("default deck", warning);
    }

    [Fact]
    public async Task A_file_with_the_wrong_shape_is_kept_as_a_copy_and_warns()
    {
        WritePages("""{"SchemaVersion":2,"ActivePageId":"x","Pages":[]}""");

        var repo = new FilePageRepository(_dir.Root);

        Assert.Equal("home", (await repo.GetActiveAsync(Ct)).Id);
        Assert.Single(CorruptCopies());
        Assert.NotNull(repo.LoadWarning);
    }

    [Fact]
    public async Task A_button_without_an_id_is_still_treated_as_invalid()
    {
        WritePages("""{"Pages":[{"Id":"p","Name":"P","Columns":2,"Rows":2,"Buttons":[{"Column":0,"Row":0,"Title":"No id"}]}]}""");

        var repo = new FilePageRepository(_dir.Root);

        Assert.Equal("home", (await repo.GetActiveAsync(Ct)).Id);
        Assert.Single(CorruptCopies());
        Assert.NotNull(repo.LoadWarning);
    }

    [Fact]
    public async Task The_warning_is_null_when_the_file_is_valid_or_missing()
    {
        Assert.Null(new FilePageRepository(_dir.Root).LoadWarning);

        WritePages(LenientFile);
        Assert.Null(new FilePageRepository(_dir.Root).LoadWarning);
    }

    [Fact]
    public void The_reason_for_an_unusable_file_is_logged_as_a_warning()
    {
        WritePages("{ this is not json");
        var logger = new CapturingLogger<FilePageRepository>();

        _ = new FilePageRepository(_dir.Root, logger).LoadWarning;

        var entry = Assert.Single(logger.Entries, e => e.Level == LogLevel.Warning);
        Assert.Contains("pages.json could not be used", entry.Message);
        Assert.Contains("kept as", entry.Message);
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }
}
