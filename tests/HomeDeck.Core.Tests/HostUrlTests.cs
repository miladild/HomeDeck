using HomeDeck.Core.Client;

namespace HomeDeck.Core.Tests;

public class HostUrlTests
{
    [Theory]
    [InlineData("ws://192.168.1.20:8910/", "ws://192.168.1.20:8910/")]
    [InlineData("192.168.1.20:8910", "ws://192.168.1.20:8910/")]
    [InlineData("  192.168.1.20:8942/  ", "ws://192.168.1.20:8942/")]
    [InlineData("WS://192.168.1.20:8910", "ws://192.168.1.20:8910/")]
    [InlineData("wss://pc.example:9000/", "wss://pc.example:9000/")]
    [InlineData("my-pc:8910", "ws://my-pc:8910/")]
    [InlineData("[fe80::1]:8942", "ws://[fe80::1]:8942/")]
    public void Accepts_addresses_with_or_without_scheme(string typed, string expected)
    {
        Assert.True(HostUrl.TryNormalize(typed, out var url));
        Assert.Equal(expected, url.ToString());
    }

    [Theory]
    [InlineData("192.168.1.20", 8910)]
    [InlineData("my-pc", 8910)]
    [InlineData("[fe80::1]", 8910)]
    [InlineData("192.168.1.20:80", 80)]
    [InlineData("ws://192.168.1.20/", 80)]
    public void Default_port_applies_only_to_a_bare_address_without_one(string typed, int port)
    {
        Assert.True(HostUrl.TryNormalize(typed, out var url));
        Assert.Equal(port, url.Port);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ws://")]
    [InlineData("http://192.168.1.20:8910/")]
    [InlineData("ws:192.168.1.20")]
    [InlineData("192.168.1.20:port")]
    [InlineData("192.168.1.20 8910")]
    [InlineData("user@192.168.1.20:8910")]
    public void Rejects_what_is_not_an_address(string? typed)
    {
        Assert.False(HostUrl.TryNormalize(typed, out var url));
        Assert.Null(url);
    }
}
