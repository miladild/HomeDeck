using System.Buffers;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using HomeDeck.Shared.Protocol;
using Microsoft.Extensions.Logging;

namespace HomeDeck.Server;

/// <summary>
/// Wraps a single connected client. The server owns this; <see cref="IConnectionHandler"/>
/// is the upper layer (page lookup, action invocation).
/// </summary>
public sealed class HomeDeckConnection : IAsyncDisposable
{
    private readonly WebSocket _socket;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    public string Id { get; } = Guid.NewGuid().ToString("N");

    public HomeDeckConnection(WebSocket socket, ILogger logger)
    {
        _socket = socket;
        _logger = logger;
    }

    public async IAsyncEnumerable<HomeDeckMessage> ReceiveAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(8 * 1024);
        try
        {
            while (_socket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
            {
                using var ms = new MemoryStream();
                WebSocketReceiveResult result;
                do
                {
                    result = await _socket.ReceiveAsync(buffer, cancellationToken).ConfigureAwait(false);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        await _socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, cancellationToken).ConfigureAwait(false);
                        yield break;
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
                catch (JsonException ex)
                {
                    _logger.LogWarning(ex, "Connection {Id}: malformed message dropped", Id);
                    continue;
                }

                if (message is not null)
                {
                    yield return message;
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    public async Task SendAsync(HomeDeckMessage message, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(message, HomeDeckJson.Options);
        await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _socket.SendAsync(json, WebSocketMessageType.Text, endOfMessage: true, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_socket.State == WebSocketState.Open)
            {
                await _socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch
        {
            // best-effort close
        }
        _socket.Dispose();
        _sendLock.Dispose();
    }
}
