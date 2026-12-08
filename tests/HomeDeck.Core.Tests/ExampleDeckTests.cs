using HomeDeck.Core.Devices.Input;
using HomeDeck.Core.Pages;

namespace HomeDeck.Core.Tests;

/// <summary>Keeps the example deck that the setup guide tells people to copy loadable and valid.</summary>
public sealed class ExampleDeckTests
{
    [Fact]
    public async Task ExampleDeck_LoadsWithValidHotkeysAndPageLinks()
    {
        using var temp = new TempDirectory();
        var source = Path.Combine(AppContext.BaseDirectory, "examples", "pages.json");
        File.Copy(source, temp.PathTo("pages.json"));

        var pages = await new FilePageRepository(temp.Root).GetAllAsync(CancellationToken.None);

        Assert.Equal(["home", "media", "apps"], pages.Select(p => p.Id));
        Assert.Empty(Directory.GetFiles(temp.Root, "*.corrupt-*"));
        foreach (var invocation in pages.SelectMany(p => p.Buttons).SelectMany(b => b.OnPress))
        {
            if (invocation.Parameters.TryGetValue("hotkey", out var hotkey))
            {
                Assert.NotEqual(VirtualKey.None, HotkeyParser.Parse(hotkey!).MainKey);
            }

            if (invocation.Parameters.TryGetValue("pageId", out var pageId))
            {
                Assert.Contains(pages, p => p.Id == pageId);
            }
        }
    }
}
