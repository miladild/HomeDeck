using System.Buffers;
using System.Net.WebSockets;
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
    private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(2);

    private readonly WebSocket _socket;
    private readonly ILogger _logger;
    private readonly int _maxMessageBytes;
    // Never disposed: a late broadcast may still be waiting on it, and it holds no handle.
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    public string Id { get; } = Guid.NewGuid().ToString("N");

    /// <summary>Paired device id. Set once the hello is accepted; null before that.</summary>
    public string? ClientId { get; internal set; }

    private volatile bool _revoked;

    /// <summary>True once the device was removed. A revoked connection must not dispatch any further press.</summary>
    public bool IsRevoked => _revoked;

    internal void Revoke() => _revoked = true;

    public HomeDeckConnection(WebSocket socket, ILogger logger, int maxMessageBytes = 64 * 1024)
    {
        _socket = socket;
        _logger = logger;
        _maxMessageBytes = maxMessageBytes;
    }

    public async IAsyncEnumerable<HomeDeckMessage> ReceiveAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(8 * 1024);
        using var ms = new MemoryStream();
        try
        {
            while (_socket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
            {
                ms.SetLength(0);
                ValueWebSocketReceiveResult result;
                do
                {
                    result = await _socket.ReceiveAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        await CloseAsync(WebSocketCloseStatus.NormalClosure).ConfigureAwait(false);
                        yield break;
                    }
                    if (ms.Length + result.Count > _maxMessageBytes)
                    {
                        _logger.LogWarning("Connection {Id}: message over {Max} bytes, closing", Id, _maxMessageBytes);
                        await CloseAsync(WebSocketCloseStatus.MessageTooBig).ConfigureAwait(false);
                        yield break;
                    }
                    ms.Write(buffer, 0, result.Count);
                }
                while (!result.EndOfMessage);

                HomeDeckMessage? message;
                try
                {
                    message = JsonSerializer.Deserialize<HomeDeckMessage>(
                        ms.GetBuffer().AsSpan(0, (int)ms.Length), HomeDeckJson.Options);
                }
                catch (Exception ex) when (ex is JsonException or NotSupportedException)
                {
                    // NotSupportedException: the "type" discriminator is missing.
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

    public Task SendAsync(HomeDeckMessage message, CancellationToken cancellationToken)
        => SendAsync(JsonSerializer.SerializeToUtf8Bytes(message, HomeDeckJson.Options), cancellationToken);

    internal async Task SendAsync(ReadOnlyMemory<byte> payload, CancellationToken cancellationToken)
    {
        await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(SendTimeout);
            try
            {
                await _socket.SendAsync(payload, WebSocketMessageType.Text, endOfMessage: true, timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                _socket.Abort(); // stalled peer: drop this connection only
                throw;
            }
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await CloseAsync(WebSocketCloseStatus.NormalClosure).ConfigureAwait(false);
        _socket.Dispose();
    }

    internal async Task CloseAsync(WebSocketCloseStatus status)
    {
        if (_socket.State is not (WebSocketState.Open or WebSocketState.CloseReceived))
        {
            return;
        }
        try
        {
            using var timeout = new CancellationTokenSource(CloseTimeout);
            await _socket.CloseAsync(status, null, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogDebug("Connection {Id}: close failed: {Reason}", Id, ex.Message);
        }
    }
}
