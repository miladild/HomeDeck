using HomeDeck.Core.Pages;

namespace HomeDeck.Core.Tests;

/// <summary>A hand-edited pages.json is never saved over without a copy when saving would lose part of it.</summary>
public sealed class PagesFileBackupTests : IDisposable
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly TempDirectory _dir = new();

    public void Dispose() => _dir.Dispose();

    private string PagesPath => _dir.PathTo("pages.json");

    private string[] Backups() => Directory.GetFiles(_dir.Root, "pages.original.bak*");

    private static string Deck(string tileMembers, string buttonsName = "Buttons") =>
        $$"""
        {"SchemaVersion":2,"ActivePageId":"home","Pages":[
          {"Id":"home","Name":"Home","Columns":4,"Rows":4,"{{buttonsName}}":[
            {"Id":"a","Column":0,"Row":0,"Title":"A"{{tileMembers}}}
          ]},
          {"Id":"other","Name":"Other","Columns":4,"Rows":4,"Buttons":[]}
        ]}
        """;

    public static TheoryData<string, string> Misspellings => new()
    {
        { "Params", Deck(""","States":[],"OnPress":[{"ActionId":"homedeck.keyboard.hotkey","Params":{"hotkey":"Win+L"}}]""") },
        { "OnPresses", Deck(""","States":[],"OnPresses":[{"ActionId":"homedeck.page.back","Parameters":{}}]""") },
        { "Tiles", Deck("", buttonsName: "Tiles") },
        // Nothing is missing here, but the value would still be lost.
        { "Colour", Deck(""","Colour":"#112233","States":[],"OnPress":[]""") },
    };

    [Theory]
    [MemberData(nameof(Misspellings))]
    public async Task A_misspelt_property_warns_and_the_original_is_copied_before_the_first_save(string name, string json)
    {
        File.WriteAllText(PagesPath, json);
        var original = File.ReadAllBytes(PagesPath);
        var repo = new FilePageRepository(_dir.Root);

        Assert.Contains(name, repo.LoadWarning);
        Assert.Empty(Backups());
        Assert.Equal(original, File.ReadAllBytes(PagesPath));

        await repo.OpenPageAsync("other", Ct);

        Assert.Equal(original, File.ReadAllBytes(Assert.Single(Backups())));
    }

    [Fact]
    public async Task A_file_that_only_omits_States_is_copied_once_and_not_warned_about()
    {
        File.WriteAllText(PagesPath, Deck(""));
        var repo = new FilePageRepository(_dir.Root);
        Assert.Null(repo.LoadWarning);

        await repo.OpenPageAsync("other", Ct);
        await repo.GoBackAsync(Ct);

        // Later starts read the complete file that was saved.
        for (var start = 0; start < 3; start++)
        {
            var again = new FilePageRepository(_dir.Root);
            Assert.Null(again.LoadWarning);
            await again.SetActiveAsync(start % 2 == 0 ? "other" : "home", Ct);
        }

        Assert.Single(Backups());
    }

    [Fact]
    public async Task The_same_original_put_back_is_not_copied_again_but_a_different_one_is()
    {
        foreach (var json in new[] { Deck(""), Deck(""), Deck("") })
        {
            File.WriteAllText(PagesPath, json);
            await new FilePageRepository(_dir.Root).SetActiveAsync("other", Ct);
        }

        var first = Assert.Single(Backups());

        File.WriteAllText(PagesPath, Deck(""","Note":"mine" """));
        await new FilePageRepository(_dir.Root).SetActiveAsync("other", Ct);

        Assert.Equal(2, Backups().Length);
        Assert.Equal(Deck(""), File.ReadAllText(first));
    }

    [Fact]
    public async Task A_file_HomeDeck_saved_itself_is_neither_warned_about_nor_copied()
    {
        await new FilePageRepository(_dir.Root).SetActiveAsync("pages", Ct);

        var repo = new FilePageRepository(_dir.Root);
        Assert.Null(repo.LoadWarning);
        await repo.SetActiveAsync("home", Ct);

        Assert.Empty(Backups());
    }

    [Fact]
    public void The_example_deck_has_nothing_that_is_ignored()
    {
        File.Copy(Path.Combine(AppContext.BaseDirectory, "examples", "pages.json"), PagesPath);

        Assert.Null(new FilePageRepository(_dir.Root).LoadWarning);
    }
}
