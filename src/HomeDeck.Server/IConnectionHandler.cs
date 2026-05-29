using HomeDeck.Shared.Protocol;

namespace HomeDeck.Server;

/// <summary>
/// Bridge between the transport-level <see cref="HomeDeckConnection"/> and the
/// application logic (page repo, action invoker). Implemented in the host app.
/// </summary>
public interface IConnectionHandler
{
    Task OnConnectedAsync(HomeDeckConnection connection, CancellationToken cancellationToken);
    Task OnMessageAsync(HomeDeckConnection connection, HomeDeckMessage message, CancellationToken cancellationToken);
    Task OnDisconnectedAsync(HomeDeckConnection connection, CancellationToken cancellationToken);
}
