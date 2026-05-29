using HomeDeck.Shared.Models;
using DeckPage = HomeDeck.Shared.Models.Page;

namespace HomeDeck.Client.Networking;

public interface IHomeDeckClientConnection : IAsyncDisposable
{
    bool IsConnected { get; }

    event EventHandler<bool>? ConnectionChanged;
    event EventHandler<DeckPage>? PageReceived;
    event EventHandler<(string ButtonId, string StateId)>? StateUpdated;

    Task ConnectAsync(Uri url, string clientName, CancellationToken cancellationToken);
    Task PressAsync(string buttonId, CancellationToken cancellationToken);
    Task DisconnectAsync();
}
