using HomeDeck.Core.Actions;
using HomeDeck.Core.Devices.Display;
using HomeDeck.Core.Devices.Input;
using HomeDeck.Core.Pages;
using HomeDeck.Shared.Models;
using Microsoft.Extensions.Logging.Abstractions;

namespace HomeDeck.Core.Tests;

/// <summary>
/// What the phone is told when an action fails: the reason when it is known to be safe, otherwise what to check.
/// Exception text that can hold PC paths is never passed on.
/// </summary>
public sealed class ActionFailureMessageTests : IDisposable
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private const string SecretPath = @"C:\Users\someone\AppData\Local\HomeDeck\secret.json";

    private readonly TempDirectory _dir = new();

    public void Dispose() => _dir.Dispose();

    private static ActionRegistry RegistryThatThrows(string actionId) =>
        Registry(new DelegateAction(actionId, (_, _) => throw new IOException($"Could not read {SecretPath}")));

    private static ActionRegistry Registry(params IAction[] actions)
    {
        var registry = new ActionRegistry();
        foreach (var action in actions)
        {
            registry.Register(action);
        }

        return registry;
    }

    private static DeckButton Tile(string id, string title, params ActionInvocation[] onPress) =>
        new(id, 0, 0, title, null, null, null, [], onPress);

    [Fact]
    public async Task An_unexpected_exception_gives_a_short_message_without_paths_or_user_names()
    {
        var invoker = new ActionInvoker(RegistryThatThrows("homedeck.shell.launch"), new NoServices(),
            NullLogger<ActionInvoker>.Instance);

        var result = await invoker.InvokeAsync(new ActionInvocation("homedeck.shell.launch", new Dictionary<string, string?>()), Ct);

        Assert.False(result.Success);
        var message = result.Message!;
        Assert.DoesNotContain("C:\\", message);
        Assert.DoesNotContain("someone", message);
        Assert.DoesNotContain("secret.json", message);
        Assert.Contains("homedeck.shell.launch", message);
        Assert.Contains("pages.json", message);
        Assert.DoesNotContain(" log", message);
    }

    [Theory]
    [InlineData("Ctrl+Shfit+M", "Unrecognized hotkey token 'Shfit'.")]
    [InlineData("A+B", "Hotkey 'A+B' has more than one main key.")]
    public async Task A_hotkey_typo_still_says_what_is_wrong(string hotkey, string reason)
    {
        var invoker = new ActionInvoker(
            Registry(new DelegateAction("homedeck.keyboard.hotkey", (context, _) =>
            {
                HotkeyParser.Parse(context.GetRequiredParameter("hotkey"));
                return Task.FromResult(ActionResult.Ok());
            })),
            new NoServices(),
            NullLogger<ActionInvoker>.Instance);

        var result = await invoker.InvokeAsync(new ActionInvocation("homedeck.keyboard.hotkey",
            new Dictionary<string, string?> { ["hotkey"] = hotkey }), Ct);

        Assert.False(result.Success);
        Assert.Equal(reason, result.Message);
    }

    [Theory]
    [InlineData("homedeck.page.open", "not read-only")]
    [InlineData("homedeck.display.setup.save", "monitors on the PC")]
    public async Task The_advice_fits_the_kind_of_action(string actionId, string advice)
    {
        var invoker = new ActionInvoker(RegistryThatThrows(actionId), new NoServices(), NullLogger<ActionInvoker>.Instance);

        var result = await invoker.InvokeAsync(new ActionInvocation(actionId, new Dictionary<string, string?>()), Ct);

        Assert.Contains(advice, result.Message);
        Assert.DoesNotContain("someone", result.Message);
    }

    [Fact]
    public async Task A_failed_tile_names_the_tile_and_hides_the_exception_text()
    {
        var invoker = new ActionInvoker(RegistryThatThrows("homedeck.shell.launch"), new NoServices(),
            NullLogger<ActionInvoker>.Instance);
        var presses = new ButtonPressHandler(invoker, NullLogger<ButtonPressHandler>.Instance);
        var button = Tile("launch-tool", "Open Tool",
            new ActionInvocation("homedeck.shell.launch", new Dictionary<string, string?>()));

        var result = await presses.HandleAsync(button, Ct);

        Assert.False(result.Success);
        Assert.Contains("Open Tool", result.Message);
        Assert.DoesNotContain("C:\\", result.Message);
        Assert.DoesNotContain("someone", result.Message);
    }

    [Fact]
    public async Task A_refusal_message_is_still_shown_with_the_tile_name()
    {
        var invoker = new ActionInvoker(
            Registry(new DelegateAction("homedeck.display.toggle",
                (_, _) => throw new InvalidOperationException("Monitor not found: DISPLAY9"))),
            new NoServices(),
            NullLogger<ActionInvoker>.Instance);
        var presses = new ButtonPressHandler(invoker, NullLogger<ButtonPressHandler>.Instance);

        var result = await presses.HandleAsync(
            Tile("monitor", "Desk monitor", new ActionInvocation("homedeck.display.toggle",
                new Dictionary<string, string?> { ["device"] = "DISPLAY9" })),
            Ct);

        Assert.Equal("Tile \"Desk monitor\" failed: Monitor not found: DISPLAY9", result.Message);
    }

    [Fact]
    public async Task A_tile_with_no_title_is_named_by_its_id()
    {
        var invoker = new ActionInvoker(RegistryThatThrows("homedeck.shell.launch"), new NoServices(),
            NullLogger<ActionInvoker>.Instance);
        var presses = new ButtonPressHandler(invoker, NullLogger<ButtonPressHandler>.Instance);

        var result = await presses.HandleAsync(
            Tile("tile-7", "", new ActionInvocation("homedeck.shell.launch", new Dictionary<string, string?>())),
            Ct);

        Assert.Contains("\"tile-7\"", result.Message);
    }

    [Fact]
    public async Task A_press_that_throws_inside_the_deck_gives_a_short_message_naming_the_tile()
    {
        var pages = new FilePageRepository(_dir.Root);
        var view = new InMemoryDeckViewState();
        var displays = new FakeDisplayController();
        var setups = new FileMonitorSetupStore(_dir.Root);
        var deck = new DeckService(pages, pages, view, new ThrowingPresses(), displays, setups, setups,
            NullLogger<DeckService>.Instance);

        var result = await deck.PressAsync("open-pages", Ct);

        Assert.False(result.Success);
        Assert.Equal(
            "Tile \"open-pages\" failed. Check that pages.json on the PC is not read-only or open in another program.",
            result.Message);
        Assert.DoesNotContain("C:\\", result.Message);
    }

    private sealed class ThrowingPresses : IButtonPressHandler
    {
        public Task<ActionResult> HandleAsync(DeckButton button, CancellationToken cancellationToken) =>
            throw new IOException($"Could not read {SecretPath}");
    }
}
