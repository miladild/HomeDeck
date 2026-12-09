using HomeDeck.Core.Devices.Display;
using HomeDeck.Core.Pages;

namespace HomeDeck.Core.Tests;

public sealed class MonitorSetupsPageFactoryTests
{
    [Theory]
    [InlineData("DISPLAY1", "Desk left")]
    [InlineData("DISPLAY3", "Old name")]
    public void A_monitor_shows_an_alias_saved_under_any_of_its_names(string aliasedName, string alias)
    {
        var title = MonitorTitle(new Dictionary<string, string> { [aliasedName] = alias });

        Assert.Equal($"1: {alias}", title);
    }

    [Fact]
    public void The_alias_under_the_listed_name_wins()
    {
        var title = MonitorTitle(new Dictionary<string, string> { ["DISPLAY3"] = "Old name", ["DISPLAY1"] = "Desk left" });

        Assert.Equal("1: Desk left", title);
    }

    private static string MonitorTitle(Dictionary<string, string> aliases)
    {
        var monitor = new MonitorInfo("DISPLAY1", "Contoso Pro 27", true, false, 2560, 1440, 1, null)
        {
            OtherNames = ["DISPLAY3"],
        };

        var page = MonitorSetupsPageFactory.Create([monitor], aliases, []);

        return page.Buttons.Single(b => b.Id.StartsWith("monitor-", StringComparison.Ordinal)).Title;
    }
}
