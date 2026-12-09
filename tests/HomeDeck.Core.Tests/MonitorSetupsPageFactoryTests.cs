using HomeDeck.Core.Devices.Display;
using HomeDeck.Core.Pages;

namespace HomeDeck.Core.Tests;

public sealed class MonitorSetupsPageFactoryTests
{
    [Fact]
    public void A_monitor_shows_the_alias_under_its_listed_name()
    {
        var title = MonitorTitle(new Dictionary<string, string> { ["DISPLAY3"] = "TV", ["DISPLAY1"] = "Desk left" });

        Assert.Equal("1: Desk left", title);
    }

    [Theory]
    [InlineData(true, "1: Contoso Pro 27")]
    [InlineData(false, "1: Contoso Pro 27 — off")]
    public void A_monitor_does_not_take_an_alias_saved_under_another_name(bool attached, string expected)
    {
        var title = MonitorTitle(new Dictionary<string, string> { ["DISPLAY3"] = "TV" }, attached);

        Assert.Equal(expected, title);
    }

    private static string MonitorTitle(Dictionary<string, string> aliases, bool attached = true)
    {
        var monitor = new MonitorInfo("DISPLAY1", "Contoso Pro 27", attached, false, 2560, 1440, 1, null)
        {
            OtherNames = ["DISPLAY3"],
        };

        var page = MonitorSetupsPageFactory.Create([monitor], aliases, []);

        return page.Buttons.Single(b => b.Id.StartsWith("monitor-", StringComparison.Ordinal)).Title;
    }
}
