using HomeDeck.Shared.Models;
using HomeDeck.Shared.Protocol;

namespace HomeDeck.Core.Client;

public interface IHomeDeckClientConnection : IAsyncDisposable
{
    ConnectionState State { get; }
    event EventHandler<ConnectionState>? StateChanged;
    event EventHandler<Page>? PageReceived;
    event EventHandler<ErrorMessage>? ErrorReceived;

    /// <summary>Returns after the first success; throws if the first attempt fails.</summary>
    Task ConnectAsync(Uri url, string clientName, CancellationToken cancellationToken);

    /// <summary>False when not connected; never throws for a dropped socket.</summary>
    Task<bool> PressAsync(string buttonId, CancellationToken cancellationToken);

    /// <summary>App backgrounded: drop the socket, remember the session.</summary>
    Task SuspendAsync();

    /// <summary>Reconnect immediately.</summary>
    void Resume();

    Task DisconnectAsync();
}
