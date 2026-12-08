using System.Buffers;
using System.Net.WebSockets;
using System.Text.Json;
using HomeDeck.Shared.Models;
using HomeDeck.Shared.Protocol;

namespace HomeDeck.Core.Client;

/// <summary>
/// Self-healing client socket. One loop task per session owns the socket, so reconnect
/// and disconnect cannot race. Events are raised on arbitrary threads.
/// </summary>
public sealed class HomeDeckClientConnection : IHomeDeckClientConnection
{
    private const int MaxMessageBytes = 1024 * 1024;
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan KeepAlive = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(1);
    private static readonly double[] BackoffSeconds = [0.5, 1, 2, 4, 8, 10];

    private readonly object _sync = new();
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly string _clientId = Guid.NewGuid().ToString("N");
    private Session? _session;
    private ConnectionState _state;
    private bool _disposed;

    public ConnectionState State
    {
        get { lock (_sync) { return _state; } }
    }

    public event EventHandler<ConnectionState>? StateChanged;
    public event EventHandler<Page>? PageReceived;
    public event EventHandler<ErrorMessage>? ErrorReceived;

    public async Task ConnectAsync(Uri url, string clientName, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(url);
        var session = new Session(url, clientName);
        Session? previous;
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            previous = _session;
            _session = session;
        }

        await EndAsync(previous).ConfigureAwait(false);
        SetState(session, ConnectionState.Connecting);
        lock (_sync)
        {
            if (_session == session)
            {
                session.Loop = Task.Run(() => RunAsync(session), CancellationToken.None);
            }
        }

        try
        {
            await session.First.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            SetState(session, ConnectionState.Disconnected);
            lock (_sync)
            {
                if (_session == session)
                {
                    _session = null;
                }
            }
            await EndAsync(session).ConfigureAwait(false);
            throw;
        }
    }

    public async Task<bool> PressAsync(string buttonId, CancellationToken cancellationToken)
    {
        ClientWebSocket? socket;
        lock (_sync) { socket = _session is { Suspended: false } s ? s.Socket : null; }
        if (socket is not { State: WebSocketState.Open })
        {
            return false;
        }

        try
        {
            await SendAsync(socket, new ButtonPressMessage(buttonId), cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    public async Task SuspendAsync()
    {
        Session? session;
        ClientWebSocket? socket;
        lock (_sync)
        {
            session = _session;
            if (session is null || session.Suspended)
            {
                return;
            }
            session.Suspended = true;
            session.Wake = NewSignal();
            socket = session.Socket;
        }

        SetState(session, ConnectionState.Disconnected);
        await CloseOutputAsync(socket).ConfigureAwait(false);
        lock (_sync)
        {
            // Skipped if Resume() ran while closing; the closed socket reconnects on its own.
            if (session.Suspended)
            {
                _ = session.Attempt?.CancelAsync();
            }
        }
    }

    public void Resume()
    {
        Session? session;
        bool wasSuspended;
        lock (_sync)
        {
            session = _session;
            if (session is null)
            {
                return;
            }
            wasSuspended = session.Suspended;
            session.Suspended = false;
            session.Wake.TrySetResult();
        }

        if (wasSuspended)
        {
            SetState(session, session.First.Task.IsCompleted ? ConnectionState.Reconnecting : ConnectionState.Connecting);
        }
    }

    public async Task DisconnectAsync()
    {
        Session? session;
        lock (_sync)
        {
            session = _session;
            _session = null;
        }
        await EndAsync(session).ConfigureAwait(false);
        SetState(null, ConnectionState.Disconnected);
    }

    public async ValueTask DisposeAsync()
    {
        lock (_sync) { _disposed = true; }
        await DisconnectAsync().ConfigureAwait(false);
    }

    private async Task EndAsync(Session? session)
    {
        if (session is null)
        {
            return;
        }
        ClientWebSocket? socket;
        Task? loop;
        lock (_sync)
        {
            socket = session.Socket;
            loop = session.Loop;
        }
        session.First.TrySetCanceled();
        await CloseOutputAsync(socket).ConfigureAwait(false);
        await session.Stop.CancelAsync().ConfigureAwait(false);
        if (loop is not null)
        {
            await loop.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private async Task RunAsync(Session session)
    {
        var stop = session.Stop.Token;
        var failures = 0;
        while (!stop.IsCancellationRequested)
        {
            CancellationTokenSource? attempt = null;
            Task wake;
            lock (_sync)
            {
                if (!session.Suspended)
                {
                    session.Wake = NewSignal();
                    session.Attempt = attempt = CancellationTokenSource.CreateLinkedTokenSource(stop);
                }
                wake = session.Wake.Task;
            }

            if (attempt is null)
            {
                await wake.WaitAsync(stop).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                failures = 0;
                continue;
            }

            try
            {
                using var socket = new ClientWebSocket();
                socket.Options.KeepAliveInterval = KeepAlive;
                socket.Options.KeepAliveTimeout = KeepAlive;
                using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(attempt.Token))
                {
                    timeout.CancelAfter(ConnectTimeout);
                    await socket.ConnectAsync(session.Url, timeout.Token).ConfigureAwait(false);
                    var hello = new HelloMessage(_clientId, session.ClientName, ProtocolVersion.Current);
                    await SendAsync(socket, hello, timeout.Token).ConfigureAwait(false);
                }

                lock (_sync) { session.Socket = socket; }
                failures = 0;
                SetState(session, ConnectionState.Connected);
                session.First.TrySetResult();
                await ReceiveAsync(socket, attempt.Token).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                // A cancelled attempt means suspend or stop, not a failed connection.
                if (!session.First.Task.IsCompleted && !attempt.IsCancellationRequested)
                {
                    session.First.TrySetException(ex is OperationCanceledException
                        ? new TimeoutException("Timed out connecting to the host.", ex)
                        : ex);
                    return;
                }
            }
            finally
            {
                lock (_sync)
                {
                    session.Socket = null;
                    session.Attempt = null;
                }
                attempt.Dispose();
            }

            bool suspended;
            lock (_sync)
            {
                suspended = session.Suspended;
                wake = session.Wake.Task;
            }
            if (suspended || stop.IsCancellationRequested)
            {
                continue;
            }

            SetState(session, ConnectionState.Reconnecting);
            var delay = TimeSpan.FromSeconds(BackoffSeconds[Math.Min(failures++, BackoffSeconds.Length - 1)]);
            await wake.WaitAsync(delay, stop).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private async Task ReceiveAsync(ClientWebSocket socket, CancellationToken cancellationToken)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(8 * 1024);
        using var ms = new MemoryStream();
        try
        {
            while (socket.State == WebSocketState.Open)
            {
                ms.SetLength(0);
                ValueWebSocketReceiveResult result;
                do
                {
                    result = await socket.ReceiveAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        await CloseOutputAsync(socket).ConfigureAwait(false);
                        return;
                    }
                    if (ms.Length + result.Count > MaxMessageBytes)
                    {
                        await CloseOutputAsync(socket, WebSocketCloseStatus.MessageTooBig).ConfigureAwait(false);
                        return;
                    }
                    ms.Write(buffer, 0, result.Count);
                }
                while (!result.EndOfMessage);

                Dispatch(ms.GetBuffer().AsSpan(0, (int)ms.Length));
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private void Dispatch(ReadOnlySpan<byte> json)
    {
        HomeDeckMessage? message;
        try
        {
            message = JsonSerializer.Deserialize<HomeDeckMessage>(json, HomeDeckJson.Options);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return;
        }

        switch (message)
        {
            case PageMessage page:
                PageReceived?.Invoke(this, page.Page);
                break;
            case ErrorMessage error:
                ErrorReceived?.Invoke(this, error);
                break;
        }
    }

    private async Task SendAsync(ClientWebSocket socket, HomeDeckMessage message, CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(message, HomeDeckJson.Options);
        await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(SendTimeout);
            await socket.SendAsync(payload, WebSocketMessageType.Text, endOfMessage: true, timeout.Token).ConfigureAwait(false);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    private async Task CloseOutputAsync(ClientWebSocket? socket, WebSocketCloseStatus status = WebSocketCloseStatus.NormalClosure)
    {
        if (socket is null)
        {
            return;
        }
        try
        {
            using var timeout = new CancellationTokenSource(CloseTimeout);
            await _sendLock.WaitAsync(timeout.Token).ConfigureAwait(false);
            try
            {
                if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                {
                    await socket.CloseOutputAsync(status, null, timeout.Token).ConfigureAwait(false);
                }
            }
            finally
            {
                _sendLock.Release();
            }
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or ObjectDisposedException or IOException)
        {
            // best-effort
        }
    }

    // Ignores updates from a session that has been replaced or suspended.
    private void SetState(Session? session, ConnectionState state)
    {
        lock (_sync)
        {
            if (_session != session || _state == state ||
                (session is { Suspended: true } && state != ConnectionState.Disconnected))
            {
                return;
            }
            _state = state;
        }
        StateChanged?.Invoke(this, state);
    }

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private sealed class Session(Uri url, string clientName)
    {
        public Uri Url { get; } = url;
        public string ClientName { get; } = clientName;
        // Not disposed: no timer or wait handle, and late callers may still cancel it.
        public CancellationTokenSource Stop { get; } = new();
        public TaskCompletionSource First { get; } = NewSignal();
        public TaskCompletionSource Wake { get; set; } = NewSignal();
        public CancellationTokenSource? Attempt { get; set; }
        public ClientWebSocket? Socket { get; set; }
        public Task? Loop { get; set; }
        public bool Suspended { get; set; }
    }
}
