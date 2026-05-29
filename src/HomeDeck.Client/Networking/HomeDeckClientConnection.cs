using System.Buffers;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using HomeDeck.Shared.Models;
using HomeDeck.Shared.Protocol;
using DeckPage = HomeDeck.Shared.Models.Page;

namespace HomeDeck.Client.Networking;

public sealed class HomeDeckClientConnection : IHomeDeckClientConnection
{
    private ClientWebSocket? _socket;
    private CancellationTokenSource? _cts;
    private Task? _receiveLoop;
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    public bool IsConnected => _socket?.State == WebSocketState.Open;

    public event EventHandler<bool>? ConnectionChanged;
    public event EventHandler<DeckPage>? PageReceived;
    public event EventHandler<(string ButtonId, string StateId)>? StateUpdated;

    public async Task ConnectAsync(Uri url, string clientName, CancellationToken cancellationToken)
    {
        await DisconnectAsync().ConfigureAwait(false);

        _socket = new ClientWebSocket();
        await _socket.ConnectAsync(url, cancellationToken).ConfigureAwait(false);
        ConnectionChanged?.Invoke(this, true);

        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _receiveLoop = Task.Run(() => ReceiveLoopAsync(_cts.Token));

        await SendAsync(new HelloMessage(
            ClientId: Guid.NewGuid().ToString("N"),
            ClientName: clientName,
            ProtocolVersion: ProtocolVersion.Current),
            cancellationToken).ConfigureAwait(false);
    }

    public Task PressAsync(string buttonId, CancellationToken cancellationToken)
        => SendAsync(new ButtonPressMessage(buttonId), cancellationToken);

    public async Task DisconnectAsync()
    {
        if (_cts is not null)
        {
            _cts.Cancel();
        }
        if (_socket is not null && _socket.State == WebSocketState.Open)
        {
            try
            {
                await _socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None).ConfigureAwait(false);
            }
            catch
            {
                // best-effort
            }
        }
        _socket?.Dispose();
        _socket = null;
        if (_receiveLoop is not null)
        {
            try { await _receiveLoop.ConfigureAwait(false); } catch { /* drained */ }
        }
        _receiveLoop = null;
        _cts?.Dispose();
        _cts = null;
        ConnectionChanged?.Invoke(this, false);
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync().ConfigureAwait(false);
        _sendLock.Dispose();
    }

    private async Task SendAsync(HomeDeckMessage message, CancellationToken cancellationToken)
    {
        if (_socket is null || _socket.State != WebSocketState.Open)
        {
            throw new InvalidOperationException("Not connected.");
        }

        var payload = JsonSerializer.SerializeToUtf8Bytes(message, HomeDeckJson.Options);
        await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _socket.SendAsync(payload, WebSocketMessageType.Text, endOfMessage: true, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    private async Task ReceiveLoopAsync(CancellationToken cancellationToken)
    {
        var socket = _socket;
        if (socket is null) return;

        var buffer = ArrayPool<byte>.Shared.Rent(8 * 1024);
        try
        {
            while (socket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
            {
                using var ms = new MemoryStream();
                WebSocketReceiveResult result;
                do
                {
                    result = await socket.ReceiveAsync(buffer, cancellationToken).ConfigureAwait(false);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        return;
                    }
                    ms.Write(buffer, 0, result.Count);
                }
                while (!result.EndOfMessage);

                var json = Encoding.UTF8.GetString(ms.ToArray());
                HomeDeckMessage? message;
                try
                {
                    message = JsonSerializer.Deserialize<HomeDeckMessage>(json, HomeDeckJson.Options);
                }
                catch (JsonException)
                {
                    continue;
                }

                Dispatch(message);
            }
        }
        catch (OperationCanceledException)
        {
            // expected
        }
        catch
        {
            // any other exception terminates the loop; we'll fire disconnect below
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
            ConnectionChanged?.Invoke(this, false);
        }
    }

    private void Dispatch(HomeDeckMessage? message)
    {
        switch (message)
        {
            case PageMessage pm:
                PageReceived?.Invoke(this, pm.Page);
                break;
            case StateUpdateMessage su:
                StateUpdated?.Invoke(this, (su.ButtonId, su.StateId));
                break;
        }
    }
}
