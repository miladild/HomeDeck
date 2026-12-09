using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using HomeDeck.Server.Internal;
using HomeDeck.Server.Pairing;
using HomeDeck.Shared.Protocol;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HomeDeck.Server;

/// <summary>
/// Lifetime-managed WebSocket server. Listens on all interfaces so phones on the LAN can connect.
/// A socket gets no service until its hello is accepted: no pages, no presses, no broadcasts.
/// </summary>
public sealed class HomeDeckServer : IHostedService, IAsyncDisposable
{
    private readonly HomeDeckServerOptions _options;
    private readonly IConnectionHandler _handler;
    private readonly ConnectionManager _connections;
    private readonly PairingService _pairing;
    private readonly ILogger<HomeDeckServer> _logger;

    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private Task? _acceptLoop;
    private readonly object _pendingSync = new();
    private readonly Dictionary<IPAddress, int> _pendingByAddress = new();
    private int _pendingTotal;

    public HomeDeckServer(
        IOptions<HomeDeckServerOptions> options,
        IConnectionHandler handler,
        ConnectionManager connections,
        PairingService pairing,
        ILogger<HomeDeckServer> logger)
    {
        _options = options.Value;
        _handler = handler;
        _connections = connections;
        _pairing = pairing;
        _logger = logger;
        _pairing.DeviceRemoved += OnDeviceRemoved;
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

            // Refuse before spawning work when too many sockets are still waiting for their hello.
            var remote = (tcp.Client.RemoteEndPoint as IPEndPoint)?.Address ?? IPAddress.None;
            if (!TryReservePending(remote))
            {
                _logger.LogDebug("Refused a socket from {Remote}: too many connections are waiting for hello", remote);
                tcp.Dispose();
                continue;
            }

            _ = Task.Run(() => HandleClientAsync(tcp, remote, cancellationToken), CancellationToken.None);
        }
    }

    private async Task HandleClientAsync(TcpClient tcp, IPAddress remote, CancellationToken cancellationToken)
    {
        HomeDeckConnection? connection = null;
        // The pending slot reserved by the accept loop. Released after the socket is closed, or once the hello is accepted.
        var pending = true;
        var authenticated = false;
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

            // One enumerator serves the whole socket. The handshake timer cancels it only until the hello arrives.
            using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            lifetime.CancelAfter(_options.HandshakeTimeout);
            await using var messages = connection.ReceiveAsync(lifetime.Token).GetAsyncEnumerator();

            var challenge = new ChallengeMessage(_pairing.ServerId, Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
            await connection.SendAsync(challenge, cancellationToken).ConfigureAwait(false);

            try
            {
                if (!await messages.MoveNextAsync().ConfigureAwait(false))
                {
                    return; // closed before saying anything
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogDebug("Peer {Peer} sent no hello within the handshake timeout", peer);
                return;
            }
            lifetime.CancelAfter(Timeout.Infinite);

            if (messages.Current is not HelloMessage hello)
            {
                await connection.SendAsync(
                    new ErrorMessage(ErrorCodes.ProtocolError, "The first message must be a hello."),
                    cancellationToken).ConfigureAwait(false);
                return;
            }

            if (_pairing.VerifyProof(hello.ClientId, challenge.Nonce, hello.Proof))
            {
                // Known phone: nothing to send before the welcome.
            }
            else if (_pairing.TryPair(hello.ClientId, hello.ClientName, hello.PairingCode) is { } token)
            {
                await connection.SendAsync(new PairedMessage(token), cancellationToken).ConfigureAwait(false);
            }
            else
            {
                var code = string.IsNullOrEmpty(hello.PairingCode) ? ErrorCodes.PairingRequired : ErrorCodes.PairingFailed;
                _logger.LogInformation("Connection {Id} refused: {Code}", connection.Id, code);
                await connection.SendAsync(new ErrorMessage(code, RejectionText(code)), cancellationToken).ConfigureAwait(false);
                return;
            }

            connection.ClientId = hello.ClientId;
            _connections.Add(connection);
            authenticated = true;
            pending = false;
            ReleasePending(remote);

            // A device removed while its hello was being checked must not stay connected.
            if (!_pairing.Devices.Any(d => d.ClientId == hello.ClientId))
            {
                return;
            }

            await _handler.OnConnectedAsync(connection, cancellationToken).ConfigureAwait(false);
            await _handler.OnMessageAsync(connection, hello, cancellationToken).ConfigureAwait(false);

            while (await messages.MoveNextAsync().ConfigureAwait(false))
            {
                // Messages queued behind a slow action are read after the removal; they must not run.
                if (connection.IsRevoked)
                {
                    break;
                }
                await _handler.OnMessageAsync(connection, messages.Current, cancellationToken).ConfigureAwait(false);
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
                if (authenticated)
                {
                    try
                    {
                        await _handler.OnDisconnectedAsync(connection, CancellationToken.None).ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Disconnect handler threw");
                    }
                }
                await connection.DisposeAsync().ConfigureAwait(false);
            }
            tcp.Dispose();
            // Last, so a socket that is still closing keeps its slot.
            if (pending)
            {
                ReleasePending(remote);
            }
        }
    }

    private void OnDeviceRemoved(object? sender, string? clientId)
    {
        // DisconnectAsync never throws, so the discarded task cannot fault unobserved.
        _ = _connections.DisconnectAsync(clientId);
    }

    private bool TryReservePending(IPAddress remote)
    {
        lock (_pendingSync)
        {
            _pendingByAddress.TryGetValue(remote, out var mine);
            if (_pendingTotal >= _options.MaxPendingConnections || mine >= _options.MaxPendingPerAddress)
            {
                return false;
            }
            _pendingTotal++;
            _pendingByAddress[remote] = mine + 1;
            return true;
        }
    }

    private void ReleasePending(IPAddress remote)
    {
        lock (_pendingSync)
        {
            _pendingTotal--;
            if (_pendingByAddress.TryGetValue(remote, out var mine) && mine > 1)
            {
                _pendingByAddress[remote] = mine - 1;
            }
            else
            {
                _pendingByAddress.Remove(remote);
            }
        }
    }

    private static string RejectionText(string code) => code switch
    {
        ErrorCodes.PairingFailed => "That pairing code is wrong or has expired. Click Pair phone on the PC for a new code.",
        _ => "This device is not paired. Click Pair phone on the PC and enter the code shown.",
    };

    public async ValueTask DisposeAsync()
    {
        _pairing.DeviceRemoved -= OnDeviceRemoved;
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
