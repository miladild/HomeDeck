using System.Net;

namespace HomeDeck.Server;

public sealed class HomeDeckServerOptions
{
    /// <summary>
    /// TCP port to listen on. Default 8910; the host app sets it from <c>HOMEDECK_PORT</c> (see <see cref="ServerPortSettings"/>).
    /// 0 picks any free port.
    /// </summary>
    public int Port { get; set; } = ServerPortSettings.DefaultPort;

    /// <summary>Local address to bind. Default is all IPv4 interfaces.</summary>
    public IPAddress ListenAddress { get; set; } = IPAddress.Any;

    /// <summary>Largest inbound message; anything bigger closes the connection.</summary>
    public int MaxMessageBytes { get; set; } = 64 * 1024;

    /// <summary>Time a peer has to complete the WebSocket handshake.</summary>
    public TimeSpan HandshakeTimeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>Friendly name advertised to clients in the welcome message.</summary>
    public string ServerName { get; set; } = "HomeDeck";

    /// <summary>
    /// Stable id for this server, sent in the challenge and the welcome. The host sets it from
    /// <c>PairingService.ServerId</c>, which persists across restarts.
    /// </summary>
    public string ServerId { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>Sockets that may be open before they say hello. Extra sockets are dropped at once.</summary>
    public int MaxPendingConnections { get; set; } = 16;

    /// <summary>Unauthenticated sockets one remote address may hold, so a single machine cannot use up every slot.</summary>
    public int MaxPendingPerAddress { get; set; } = 4;
}
