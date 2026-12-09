using HomeDeck.Shared.Models;
using HomeDeck.Shared.Protocol;

namespace HomeDeck.Core.Client;

public interface IHomeDeckClientConnection : IAsyncDisposable
{
    ConnectionState State { get; }
    event EventHandler<ConnectionState>? StateChanged;
    event EventHandler<Page>? PageReceived;
    event EventHandler<ErrorMessage>? ErrorReceived;

    /// <summary>Raised when an automatic reconnect is refused, for example after the host removed this device. No further retries happen.</summary>
    event EventHandler<PairingRejectedException>? PairingRejected;

    /// <summary>Raised when an automatic attempt or an established connection fails. Another attempt follows.</summary>
    event EventHandler<Exception>? AttemptFailed;

    /// <summary>
    /// Returns once the host has accepted this device. Throws <see cref="PairingRejectedException"/> when the
    /// host refuses it, or another exception when the attempt fails. <paramref name="pairingCode"/> is used
    /// for this attempt only.
    /// </summary>
    Task ConnectAsync(Uri url, string clientName, string? pairingCode, CancellationToken cancellationToken);

    /// <summary>
    /// For a host this device paired with before: returns at once and retries with backoff until the host
    /// accepts, <see cref="DisconnectAsync"/> is called, or the host refuses (<see cref="PairingRejected"/>).
    /// </summary>
    Task KeepConnectingAsync(Uri url, string clientName);

    /// <summary>False when not connected; never throws for a dropped socket.</summary>
    Task<bool> PressAsync(string buttonId, CancellationToken cancellationToken);

    /// <summary>App backgrounded: drop the socket, remember the session.</summary>
    Task SuspendAsync();

    /// <summary>Reconnect immediately.</summary>
    void Resume();

    Task DisconnectAsync();
}
