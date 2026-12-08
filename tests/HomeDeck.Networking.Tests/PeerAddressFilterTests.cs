using System.Net;
using HomeDeck.Server.Internal;

namespace HomeDeck.Networking.Tests;

public class PeerAddressFilterTests
{
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    [InlineData("10.1.2.3")]
    [InlineData("172.16.0.1")]
    [InlineData("172.31.255.255")]
    [InlineData("192.168.1.20")]
    [InlineData("169.254.10.10")]
    [InlineData("100.64.0.1")]
    [InlineData("100.127.255.255")]
    [InlineData("::ffff:192.168.1.20")]
    public void Allows_local_peers(string address)
        => Assert.True(PeerAddressFilter.IsAllowed(IPAddress.Parse(address)));

    [Theory]
    [InlineData("8.8.8.8")]
    [InlineData("172.15.0.1")]
    [InlineData("172.32.0.1")]
    [InlineData("192.169.0.1")]
    [InlineData("100.63.255.255")]
    [InlineData("100.128.0.1")]
    [InlineData("::ffff:8.8.8.8")]
    [InlineData("2001:db8::1")]
    public void Refuses_other_peers(string address)
        => Assert.False(PeerAddressFilter.IsAllowed(IPAddress.Parse(address)));
}
