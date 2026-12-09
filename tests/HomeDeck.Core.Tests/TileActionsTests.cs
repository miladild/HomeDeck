using HomeDeck.Core.Pages;

namespace HomeDeck.Core.Tests;

public sealed class TileActionsTests
{
    private static Dictionary<string, string?> Values(params (string Key, string? Value)[] values) =>
        values.ToDictionary(v => v.Key, v => v.Value);

    [Theory]
    [InlineData("Ctrl+Shift+M")]
    [InlineData("MediaPlayPause")]
    [InlineData("volumeup")]
    [InlineData("Win+L")]
    public void A_hotkey_the_PC_can_press_is_accepted(string hotkey)
    {
        var action = TileActions.TryCreate("homedeck.keyboard.hotkey", Values(("hotkey", $" {hotkey} ")), out var error);

        Assert.Null(error);
        Assert.Equal(hotkey, action!.Parameters["hotkey"]);
    }

    [Theory]
    [InlineData("", "Keys")]
    [InlineData("Ctrl+Shift", "Add a key")]
    [InlineData("Ctrl+Banana", "Banana")]
    [InlineData("A+B", "more than one main key")]
    public void A_hotkey_that_cannot_work_says_why(string hotkey, string expected)
    {
        var action = TileActions.TryCreate("homedeck.keyboard.hotkey", Values(("hotkey", hotkey)), out var error);

        Assert.Null(action);
        Assert.Contains(expected, error);
    }

    [Fact]
    public void A_launch_path_loses_its_quotes_and_empty_arguments_are_left_out()
    {
        var action = TileActions.TryCreate(
            "homedeck.shell.launch",
            Values(("path", "\"C:\\Tools\\My App\\app.exe\""), ("args", "  "), ("hotkey", "Win+L")),
            out _);

        Assert.Equal(["path"], action!.Parameters.Keys);
        Assert.Equal("C:\\Tools\\My App\\app.exe", action.Parameters["path"]);
    }

    [Theory]
    [InlineData("homedeck.page.open")]
    [InlineData("homedeck.display.toggle")]
    [InlineData("homedeck.display.setup.apply")]
    [InlineData("homedeck.shell.launch")]
    [InlineData("nonsense")]
    [InlineData("")]
    public void Nothing_is_created_without_the_required_settings(string actionId)
    {
        Assert.Null(TileActions.TryCreate(actionId, Values(), out var error));
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void Every_offered_action_is_one_the_host_registers()
    {
        var registered = typeof(HomeDeck.Actions.BuiltIn.BuiltInActionsRegistration).Assembly.GetTypes()
            .SelectMany(t => t.GetCustomAttributes(typeof(HomeDeck.Core.Actions.HomeDeckActionAttribute), false))
            .Cast<HomeDeck.Core.Actions.HomeDeckActionAttribute>()
            .Select(a => a.Id)
            .Order()
            .ToArray();

        Assert.Equal(registered, TileActions.All.Select(a => a.ActionId).Order());
    }
}
