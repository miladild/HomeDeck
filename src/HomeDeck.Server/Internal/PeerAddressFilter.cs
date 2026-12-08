using System.Net;
using System.Net.Sockets;

namespace HomeDeck.Server.Internal;

/// <summary>Allows only loopback, private, link-local and CGNAT peers.</summary>
internal static class PeerAddressFilter
{
    public static bool IsAllowed(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }
        if (IPAddress.IsLoopback(address))
        {
            return true;
        }
        if (address.AddressFamily != AddressFamily.InterNetwork)
        {
            return false;
        }

        var b = address.GetAddressBytes();
        return b[0] switch
        {
            10 => true,
            172 => b[1] is >= 16 and <= 31,
            192 => b[1] == 168,
            169 => b[1] == 254,
            100 => b[1] is >= 64 and <= 127,
            _ => false,
        };
    }
}
