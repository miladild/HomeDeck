using System.Text.Json;
using HomeDeck.Core.Client;
using HomeDeck.Core.Pages;
using HomeDeck.Shared.Models;
using HomeDeck.Shared.Protocol;

namespace HomeDeck.Core.Tests;

public sealed class PhonePageTests
{
    private const string SecretPath = @"C:\Users\someone\tool.exe";

    private static ActionInvocation Invocation(string actionId, params (string Key, string Value)[] parameters) =>
        new(actionId, parameters.ToDictionary(p => p.Key, p => (string?)p.Value));

    private static DeckButton Tile(string id, params ActionInvocation[] onPress) =>
        new(id, 1, 2, "Title " + id, "🚀", "#112233", null, [], onPress);

    private static Page PageWithSecrets()
    {
        var launch = Invocation("homedeck.shell.launch", ("path", SecretPath), ("args", SecretPath), ("pageId", SecretPath));
        var tile = Tile("launch", launch) with
        {
            CurrentStateId = SecretPath,
            States = [new ButtonState(SecretPath, SecretPath, SecretPath, SecretPath)],
        };
        tile.IconOff = SecretPath;
        tile.Badge = SecretPath;
        tile.Children = [Tile("child", launch)];
        tile.Span = 2;

        return new Page("apps", "Apps", 4, 3, [tile]) { IconGlyph = SecretPath };
    }

    [Fact]
    public void Nothing_that_can_carry_a_PC_path_reaches_the_wire()
    {
        var message = new PageMessage(PhonePage.From(PageWithSecrets()));

        var json = JsonSerializer.Serialize<HomeDeckMessage>(message, HomeDeckJson.Options);

        Assert.DoesNotContain("someone", json);
        Assert.DoesNotContain("tool.exe", json);
    }

    [Fact]
    public void What_the_phone_draws_and_presses_is_kept()
    {
        var phone = PhonePage.From(PageWithSecrets());

        Assert.Equal(("apps", "Apps", 4, 3), (phone.Id, phone.Name, phone.Columns, phone.Rows));
        var tile = Assert.Single(phone.Buttons);
        Assert.Equal(("launch", 1, 2, 2), (tile.Id, tile.Column, tile.Row, tile.Span));
        Assert.Equal(("Title launch", "🚀", "#112233"), (tile.Title, tile.Icon, tile.Color));
        var invocation = Assert.Single(tile.OnPress);
        Assert.Equal("homedeck.shell.launch", invocation.ActionId);
        Assert.Empty(invocation.Parameters);
    }

    [Fact]
    public void The_original_page_is_not_changed()
    {
        var page = PageWithSecrets();

        PhonePage.From(page);

        var tile = page.Buttons[0];
        Assert.Equal(SecretPath, tile.OnPress[0].Parameters["path"]);
        Assert.Equal(SecretPath, tile.Badge);
        Assert.Single(tile.States);
        Assert.Single(tile.Children!);
    }

    [Theory]
    [InlineData("homedeck.page.back", null)]
    [InlineData("homedeck.view.open.home", null)]
    [InlineData("homedeck.page.open", "home")]
    public void The_phones_Back_gesture_still_finds_the_way_back(string actionId, string? target)
    {
        var back = target is null ? Invocation(actionId) : Invocation(actionId, ("pageId", target));
        var page = new Page("sub", "Sub", 4, 4,
            [Tile("launch", Invocation("homedeck.shell.launch", ("path", SecretPath))), Tile("back", back)]);

        // As the phone reads it off the wire.
        var json = JsonSerializer.Serialize<HomeDeckMessage>(new PageMessage(PhonePage.From(page)), HomeDeckJson.Options);
        var received = Assert.IsType<PageMessage>(JsonSerializer.Deserialize<HomeDeckMessage>(json, HomeDeckJson.Options)).Page;

        Assert.Equal("back", DeckBackNavigation.FindBackButton(received.Id, received.Buttons)?.Id);
    }
}
