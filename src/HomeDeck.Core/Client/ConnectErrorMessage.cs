using System.Net.Sockets;
using System.Net.WebSockets;

namespace HomeDeck.Core.Client;

/// <summary>
/// What to tell the user when a connection attempt fails. Framework messages are never shown: a trimmed
/// phone build replaces them with resource keys such as <c>net_webstatus_ConnectFailure</c>.
/// </summary>
public static class ConnectErrorMessage
{
    private const string Checks =
        "Check that HomeDeck is running on the PC, that both are on the same network, " +
        "that the address and port are right, and that the PC's firewall allows HomeDeck.";

    public static string Describe(Exception error, Uri host)
    {
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(host);

        return error switch
        {
            // These two carry text written for the user.
            PairingRejectedException or HostHandshakeException => error.Message,
            // A retry that runs out of time reports a cancellation.
            TimeoutException or OperationCanceledException => $"No answer from {host.Authority}. {Checks}",
            WebSocketException or HttpRequestException or SocketException or IOException => $"Could not reach {host.Authority}. {Checks}",
            _ => $"Could not connect to {host.Authority}. {Checks}",
        };
    }
}
