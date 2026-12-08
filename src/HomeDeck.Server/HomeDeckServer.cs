using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using HomeDeck.Server.Internal;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HomeDeck.Server;

/// <summary>
/// Lifetime-managed WebSocket server. Listens on all interfaces so phones on the LAN can connect.
/// </summary>
public sealed class HomeDeckServer : IHostedService, IAsyncDisposable
{
    private readonly HomeDeckServerOptions _options;
    private readonly IConnectionHandler _handler;
    private readonly ConnectionManager _connections;
    private readonly ILogger<HomeDeckServer> _logger;

    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private Task? _acceptLoop;

    public HomeDeckServer(
        IOptions<HomeDeckServerOptions> options,
        IConnectionHandler handler,
        ConnectionManager connections,
        ILogger<HomeDeckServer> logger)
    {
        _options = options.Value;
        _handler = handler;
        _connections = connections;
        _logger = logger;
    }

    /// <summary>Port actually bound after <see cref="StartAsync"/>; 0 before.</summary>
    public int BoundPort { get; private set; }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _listener = new TcpListener(_options.ListenAddress, _options.Port);
        _listener.Start(); // throws when the port is taken; the host shows it
        BoundPort = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _cts = new CancellationTokenSource();
        _acceptLoop = Task.Run(() => AcceptLoopAsync(_cts.Token), CancellationToken.None);
        _logger.LogInformation("HomeDeck server listening on port {Port}", BoundPort);
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_cts is null)
        {
            return;
        }
        _cts.Cancel();
        try
        {
            _listener?.Stop();
        }
        catch
        {
            // ignore
        }
        if (_acceptLoop is not null)
        {
            try
            {
                await _acceptLoop.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                // shutdown best-effort
            }
        }
    }

    private async Task AcceptLoopAsync(CancellationToken cancellationToken)
    {
        var listener = _listener!;
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient tcp;
            try
            {
                tcp = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Accept failed");
                continue;
            }

            _ = Task.Run(() => HandleClientAsync(tcp, cancellationToken), CancellationToken.None);
        }
    }

    private async Task HandleClientAsync(TcpClient tcp, CancellationToken cancellationToken)
    {
        HomeDeckConnection? connection = null;
        try
        {
            if (tcp.Client.RemoteEndPoint is not IPEndPoint peer || !PeerAddressFilter.IsAllowed(peer.Address))
            {
                _logger.LogWarning("Refused non-local peer {Peer}", tcp.Client.RemoteEndPoint);
                return;
            }

            WebSocket? socket;
            using (var handshake = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                handshake.CancelAfter(_options.HandshakeTimeout);
                socket = await WebSocketHandshake.AcceptAsync(tcp, handshake.Token).ConfigureAwait(false);
            }
            if (socket is null)
            {
                return;
            }

            connection = new HomeDeckConnection(socket, _logger, _options.MaxMessageBytes);
            _connections.Add(connection);
            await _handler.OnConnectedAsync(connection, cancellationToken).ConfigureAwait(false);

            await foreach (var message in connection.ReceiveAsync(cancellationToken).ConfigureAwait(false))
            {
                await _handler.OnMessageAsync(connection, message, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // expected on shutdown
        }
        catch (Exception ex) when (IsAbruptDisconnect(ex))
        {
            // Phone backgrounded, network dropped, app force-killed — totally normal.
            _logger.LogDebug("Client connection ended abruptly: {Reason}", ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Connection error");
        }
        finally
        {
            if (connection is not null)
            {
                _connections.Remove(connection);
                try
                {
                    await _handler.OnDisconnectedAsync(connection, CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Disconnect handler threw");
                }
                await connection.DisposeAsync().ConfigureAwait(false);
            }
            tcp.Dispose();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync(CancellationToken.None).ConfigureAwait(false);
        _cts?.Dispose();
    }

    private static bool IsAbruptDisconnect(Exception ex)
    {
        // Walk the inner-exception chain so we catch socket-level resets that bubble up
        // wrapped in a WebSocketException.
        for (var e = ex; e is not null; e = e.InnerException!)
        {
            if (e is WebSocketException ws && ws.WebSocketErrorCode == WebSocketError.ConnectionClosedPrematurely)
                return true;
            if (e is SocketException se &&
                (se.SocketErrorCode == SocketError.ConnectionReset ||
                 se.SocketErrorCode == SocketError.ConnectionAborted ||
                 se.SocketErrorCode == SocketError.OperationAborted))
                return true;
        }
        return false;
    }
}
