using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using HomeDeck.Core.Client;
using HomeDeck.Server.Internal;
using HomeDeck.Server.Pairing;
using HomeDeck.Shared.Models;
using HomeDeck.Shared.Protocol;

namespace HomeDeck.Networking.Tests;

public class ConnectionTests : IDisposable
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(15);

    private readonly string _dataDirectory = Path.Combine(Path.GetTempPath(), "homedeck-net-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dataDirectory, recursive: true);
        }
        catch (IOException)
        {
            // Best effort: the temp folder is cleared eventually.
        }
        catch (UnauthorizedAccessException)
        {
            // Best effort, as above.
        }
    }

    private sealed record Transcript(IReadOnlyList<string> Texts, WebSocketCloseStatus? CloseStatus);

    private PairingService NewPairing() => new(_dataDirectory);

    private static Uri UrlFor(int port) => new($"ws://127.0.0.1:{port}/");

    private static TaskCompletionSource<T> Signal<T>() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private static HomeDeckClientConnection NewClient(out MemoryPairingStore store)
    {
        store = new MemoryPairingStore();
        return new HomeDeckClientConnection(store);
    }

    /// <summary>Pairs a fresh phone with the server's open code, then waits until it is connected.</summary>
    private static async Task ConnectWithCodeAsync(HomeDeckClientConnection client, TestServer server, string name = "test")
    {
        var code = server.Pairing.OpenPairing();
        await client.ConnectAsync(UrlFor(server.Port), name, code, CancellationToken.None).WaitAsync(Limit);
    }

    private static async Task SendAsync(WebSocket socket, HomeDeckMessage message, CancellationToken cancellationToken)
        => await socket.SendAsync(
            JsonSerializer.SerializeToUtf8Bytes(message, HomeDeckJson.Options),
            WebSocketMessageType.Text,
            endOfMessage: true,
            cancellationToken);

    private static async Task<HomeDeckMessage?> ReceiveMessageAsync(WebSocket socket, CancellationToken cancellationToken)
    {
        var buffer = new byte[64 * 1024];
        var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);
        return JsonSerializer.Deserialize<HomeDeckMessage>(buffer.AsSpan(0, result.Count), HomeDeckJson.Options);
    }

    private static async Task<ChallengeMessage> ReceiveChallengeAsync(ClientWebSocket socket, CancellationToken cancellationToken)
        => Assert.IsType<ChallengeMessage>(await ReceiveMessageAsync(socket, cancellationToken));

    /// <summary>Reads every text frame up to the close frame, which it returns with its status.</summary>
    private static async Task<Transcript> ReadUntilCloseAsync(ClientWebSocket socket, CancellationToken cancellationToken)
    {
        var buffer = new byte[64 * 1024];
        var texts = new List<string>();
        while (true)
        {
            var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                return new Transcript(texts, result.CloseStatus);
            }
            texts.Add(Encoding.UTF8.GetString(buffer, 0, result.Count));
        }
    }

    /// <summary>Reads until the server ends the socket. True when it did, with a close frame or without one.</summary>
    private static async Task<bool> WaitUntilDroppedAsync(ClientWebSocket socket, CancellationToken cancellationToken)
    {
        var buffer = new byte[1024];
        try
        {
            while (true)
            {
                var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    return true;
                }
            }
        }
        catch (WebSocketException)
        {
            return true;
        }
    }

    [Fact]
    public async Task Hello_receives_page_and_press_reaches_server()
    {
        await using var server = await TestServer.StartAsync(NewPairing());
        await using var client = NewClient(out _);
        var page = Signal<Page>();
        var error = Signal<ErrorMessage>();
        client.PageReceived += (_, p) => page.TrySetResult(p);
        client.ErrorReceived += (_, e) => error.TrySetResult(e);

        Assert.False(await client.PressAsync("early", CancellationToken.None));
        await ConnectWithCodeAsync(client, server);

        Assert.Equal(ConnectionState.Connected, client.State);
        Assert.Equal("home", (await page.Task.WaitAsync(Limit)).Id);
        Assert.True(await client.PressAsync("b1", CancellationToken.None));
        Assert.Equal("b1", (await error.Task.WaitAsync(Limit)).Description);
        Assert.Equal(new[] { "b1" }, server.Handler.Presses);
    }

    [Fact]
    public async Task Origin_header_is_rejected()
    {
        await using var server = await TestServer.StartAsync(NewPairing());
        using var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("Origin", "http://evil.example");
        socket.Options.CollectHttpResponseDetails = true;
        using var timeout = new CancellationTokenSource(Limit);

        await Assert.ThrowsAsync<WebSocketException>(() => socket.ConnectAsync(UrlFor(server.Port), timeout.Token));

        Assert.Equal(HttpStatusCode.Forbidden, socket.HttpStatusCode);
    }

    [Fact]
    public async Task Oversized_message_closes_with_MessageTooBig()
    {
        await using var server = await TestServer.StartAsync(NewPairing());
        using var socket = new ClientWebSocket();
        using var timeout = new CancellationTokenSource(Limit);
        await socket.ConnectAsync(UrlFor(server.Port), timeout.Token);

        await socket.SendAsync(new ArraySegment<byte>(new byte[64 * 1024 + 1]), WebSocketMessageType.Text, true, timeout.Token);
        var transcript = await ReadUntilCloseAsync(socket, timeout.Token);

        Assert.Equal(WebSocketCloseStatus.MessageTooBig, transcript.CloseStatus);
    }

    [Fact]
    public async Task Unpaired_client_is_rejected_and_receives_no_page()
    {
        await using var server = await TestServer.StartAsync(NewPairing());
        await using var client = NewClient(out _);
        var page = Signal<Page>();
        client.PageReceived += (_, p) => page.TrySetResult(p);

        var rejection = await Assert.ThrowsAsync<PairingRejectedException>(() =>
            client.ConnectAsync(UrlFor(server.Port), "test", null, CancellationToken.None).WaitAsync(Limit));

        Assert.Equal(ErrorCodes.PairingRequired, rejection.Code);
        Assert.Equal(ConnectionState.Disconnected, client.State);
        await Task.WhenAny(page.Task, Task.Delay(300));
        Assert.False(page.Task.IsCompleted);
        Assert.Empty(server.Connections.Connections);
    }

    [Fact]
    public async Task Forged_proof_is_refused_with_pairing_required()
    {
        var pairing = NewPairing();
        await using var server = await TestServer.StartAsync(pairing);
        var token = pairing.TryPair("phone", "Phone", pairing.OpenPairing());
        Assert.NotNull(token);

        using var socket = new ClientWebSocket();
        using var timeout = new CancellationTokenSource(Limit);
        await socket.ConnectAsync(UrlFor(server.Port), timeout.Token);
        _ = await ReceiveChallengeAsync(socket, timeout.Token);
        await SendAsync(socket, new HelloMessage("phone", "Phone", ProtocolVersion.Current, Proof: "AAAA"), timeout.Token);

        var error = Assert.IsType<ErrorMessage>(await ReceiveMessageAsync(socket, timeout.Token));
        Assert.Equal(ErrorCodes.PairingRequired, error.Code);
        Assert.Empty(server.Connections.Connections);
    }

    [Fact]
    public async Task Presses_from_an_unauthenticated_socket_do_nothing()
    {
        await using var server = await TestServer.StartAsync(NewPairing());
        using var socket = new ClientWebSocket();
        using var timeout = new CancellationTokenSource(Limit);
        await socket.ConnectAsync(UrlFor(server.Port), timeout.Token);
        _ = await ReceiveChallengeAsync(socket, timeout.Token);

        // A press before any hello: the server must refuse it without dispatching it.
        await SendAsync(socket, new ButtonPressMessage("b1"), timeout.Token);
        var transcript = await ReadUntilCloseAsync(socket, timeout.Token);

        Assert.DoesNotContain(transcript.Texts, text => text.Contains("pressed", StringComparison.Ordinal));
        Assert.Empty(server.Handler.Presses);
        Assert.Empty(server.Connections.Connections);
    }

    [Fact]
    public async Task Broadcasts_do_not_reach_unauthenticated_sockets()
    {
        await using var server = await TestServer.StartAsync(NewPairing());
        using var socket = new ClientWebSocket();
        using var timeout = new CancellationTokenSource(Limit);
        await socket.ConnectAsync(UrlFor(server.Port), timeout.Token);
        _ = await ReceiveChallengeAsync(socket, timeout.Token);

        await using var client = NewClient(out _);
        var broadcast = Signal<bool>();
        client.PageReceived += (_, p) => { if (p.Id == "broadcast") broadcast.TrySetResult(true); };
        await ConnectWithCodeAsync(client, server);

        await server.Connections.BroadcastAsync(new PageMessage(new Page("broadcast", "Broadcast", 1, 1, [])), CancellationToken.None);

        // The paired phone gets the broadcast, so the path works; the raw socket must get nothing.
        await broadcast.Task.WaitAsync(Limit);
        using var quiet = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => socket.ReceiveAsync(new ArraySegment<byte>(new byte[1024]), quiet.Token));
    }

    [Fact]
    public async Task Correct_code_pairs_the_phone_and_its_token_reconnects_without_a_code()
    {
        await using var server = await TestServer.StartAsync(NewPairing());
        await using var client = NewClient(out var store);
        await ConnectWithCodeAsync(client, server);

        Assert.Equal(ConnectionState.Connected, client.State);
        Assert.Single(server.Pairing.Devices);
        Assert.NotNull(await store.GetTokenAsync(server.Pairing.ServerId));

        await client.DisconnectAsync();
        await client.ConnectAsync(UrlFor(server.Port), "test", null, CancellationToken.None).WaitAsync(Limit);

        Assert.Equal(ConnectionState.Connected, client.State);
    }

    [Fact]
    public async Task Wrong_code_is_rejected_with_pairing_failed()
    {
        await using var server = await TestServer.StartAsync(NewPairing());
        await using var client = NewClient(out _);
        var code = server.Pairing.OpenPairing();
        var wrong = code == "000000" ? "111111" : "000000";

        var rejection = await Assert.ThrowsAsync<PairingRejectedException>(() =>
            client.ConnectAsync(UrlFor(server.Port), "test", wrong, CancellationToken.None).WaitAsync(Limit));

        Assert.Equal(ErrorCodes.PairingFailed, rejection.Code);
        Assert.Empty(server.Pairing.Devices);
    }

    [Fact]
    public async Task Removed_device_is_disconnected_and_cannot_reconnect()
    {
        await using var server = await TestServer.StartAsync(NewPairing());
        await using var client = NewClient(out var store);
        var rejected = Signal<PairingRejectedException>();
        client.PairingRejected += (_, e) => rejected.TrySetResult(e);
        await ConnectWithCodeAsync(client, server);

        Assert.True(server.Pairing.Remove(store.ClientId));

        var reason = await rejected.Task.WaitAsync(Limit);
        Assert.Equal(ErrorCodes.PairingRequired, reason.Code);
        Assert.Equal(ConnectionState.Disconnected, client.State);
        Assert.Empty(server.Connections.Connections);
        await Assert.ThrowsAsync<PairingRejectedException>(() =>
            client.ConnectAsync(UrlFor(server.Port), "test", null, CancellationToken.None).WaitAsync(Limit));
    }

    [Fact]
    public async Task Silent_socket_is_dropped_after_the_handshake_timeout()
    {
        await using var server = await TestServer.StartAsync(NewPairing(), handshakeTimeout: TimeSpan.FromMilliseconds(300));
        using var socket = new ClientWebSocket();
        using var timeout = new CancellationTokenSource(Limit);
        await socket.ConnectAsync(UrlFor(server.Port), timeout.Token);

        // Dropped means a close frame, or the transport ending. .NET aborts a pending receive that is
        // cancelled, so the second is the usual outcome here.
        Assert.True(await WaitUntilDroppedAsync(socket, timeout.Token));
        Assert.Empty(server.Connections.Connections);
    }

    [Fact]
    public async Task Reconnects_after_server_restart()
    {
        var pairing = NewPairing();
        var server = await TestServer.StartAsync(pairing);
        var port = server.Port;
        await using var client = NewClient(out _);
        await ConnectWithCodeAsync(client, server);
        var reconnecting = Signal<bool>();
        var reconnected = Signal<bool>();
        client.StateChanged += (_, state) =>
        {
            if (state == ConnectionState.Reconnecting) reconnecting.TrySetResult(true);
            if (state == ConnectionState.Connected) reconnected.TrySetResult(true);
        };

        await server.DisposeAsync();
        await reconnecting.Task.WaitAsync(Limit);
        await using var restarted = await TestServer.StartAsync(pairing, port);

        await reconnected.Task.WaitAsync(Limit);
    }

    [Fact]
    public async Task Suspend_drops_and_Resume_reconnects()
    {
        await using var server = await TestServer.StartAsync(NewPairing());
        await using var client = NewClient(out _);
        await ConnectWithCodeAsync(client, server);

        await client.SuspendAsync().WaitAsync(Limit);
        Assert.Equal(ConnectionState.Disconnected, client.State);
        Assert.False(await client.PressAsync("b1", CancellationToken.None));

        var reconnected = Signal<bool>();
        client.StateChanged += (_, state) => { if (state == ConnectionState.Connected) reconnected.TrySetResult(true); };
        client.Resume();

        await reconnected.Task.WaitAsync(Limit);
    }

    [Fact]
    public async Task Disconnect_stops_retrying()
    {
        var server = await TestServer.StartAsync(NewPairing());
        var port = server.Port;
        await using var client = NewClient(out _);
        await ConnectWithCodeAsync(client, server);
        await server.DisposeAsync();

        await client.DisconnectAsync().WaitAsync(Limit);
        using var listener = new TcpListener(IPAddress.Loopback, port);
        listener.Start();
        using var wait = new CancellationTokenSource(TimeSpan.FromSeconds(2));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await listener.AcceptTcpClientAsync(wait.Token));
        Assert.Equal(ConnectionState.Disconnected, client.State);
    }

    [Fact]
    public async Task Failed_first_attempt_throws()
    {
        var server = await TestServer.StartAsync(NewPairing());
        var port = server.Port;
        await server.DisposeAsync();
        await using var client = NewClient(out _);

        await Assert.ThrowsAnyAsync<Exception>(() => client.ConnectAsync(UrlFor(port), "test", null, CancellationToken.None).WaitAsync(Limit));

        Assert.Equal(ConnectionState.Disconnected, client.State);
    }

    [Fact]
    public async Task Start_throws_when_port_is_taken()
    {
        await using var server = await TestServer.StartAsync(NewPairing());

        await Assert.ThrowsAsync<SocketException>(() => TestServer.StartAsync(NewPairing(), server.Port));
    }

    [Fact]
    public async Task Press_queued_behind_a_running_action_does_not_run_after_removal()
    {
        await using var server = await TestServer.StartAsync(NewPairing());
        await using var client = NewClient(out var store);
        await ConnectWithCodeAsync(client, server);
        var started = Signal<bool>();
        var release = Signal<bool>();
        server.Handler.PressHook = async _ =>
        {
            started.TrySetResult(true);
            await release.Task;
        };

        await client.PressAsync("b1", CancellationToken.None);
        await started.Task.WaitAsync(Limit);
        await client.PressAsync("b2", CancellationToken.None);
        Assert.True(server.Pairing.Remove(store.ClientId));
        release.TrySetResult(true);

        await Task.Delay(300);
        Assert.Equal(new[] { "b1" }, server.Handler.Presses);
    }

    [Fact]
    public async Task Resume_after_a_rejected_reconnect_does_not_show_reconnecting()
    {
        await using var server = await TestServer.StartAsync(NewPairing());
        await using var client = NewClient(out var store);
        var rejected = Signal<PairingRejectedException>();
        client.PairingRejected += (_, e) => rejected.TrySetResult(e);
        await ConnectWithCodeAsync(client, server);
        Assert.True(server.Pairing.Remove(store.ClientId));
        await rejected.Task.WaitAsync(Limit);

        await client.SuspendAsync().WaitAsync(Limit);
        client.Resume();

        Assert.Equal(ConnectionState.Disconnected, client.State);
    }

    [Fact]
    public async Task Silent_sockets_from_one_address_are_capped_at_the_per_address_limit()
    {
        await using var server = await TestServer.StartAsync(NewPairing());
        using var timeout = new CancellationTokenSource(Limit);
        var uri = UrlFor(server.Port);
        var held = new List<ClientWebSocket>();
        try
        {
            for (var i = 0; i < 4; i++)
            {
                var socket = new ClientWebSocket();
                held.Add(socket);
                await socket.ConnectAsync(uri, timeout.Token);
            }

            using var fifth = new ClientWebSocket();
            await Assert.ThrowsAnyAsync<Exception>(() => fifth.ConnectAsync(uri, timeout.Token));
        }
        finally
        {
            foreach (var socket in held)
            {
                socket.Dispose();
            }
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_paired_message_is_stored_only_when_this_attempt_sent_a_code(bool sendCode)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using var timeout = new CancellationTokenSource(Limit);

        // A fake host: it accepts whatever hello arrives and tries to hand out a token anyway.
        var fakeHost = Task.Run(async () =>
        {
            using var tcp = await listener.AcceptTcpClientAsync(timeout.Token);
            using var socket = await WebSocketHandshake.AcceptAsync(tcp, timeout.Token);
            Assert.NotNull(socket);
            await SendAsync(socket, new ChallengeMessage("fake-host", "AAAA"), timeout.Token);
            _ = await ReceiveMessageAsync(socket, timeout.Token);
            await SendAsync(socket, new PairedMessage("forged-token"), timeout.Token);
            await SendAsync(socket, new WelcomeMessage("fake-host", "Fake", ProtocolVersion.Current, "home"), timeout.Token);
            await Task.Delay(300, timeout.Token);
        });

        var store = new MemoryPairingStore();
        await using var client = new HomeDeckClientConnection(store);
        await client.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/"), "test", sendCode ? "123456" : null, CancellationToken.None)
            .WaitAsync(Limit);
        await fakeHost;

        Assert.Equal(sendCode ? "forged-token" : null, await store.GetTokenAsync("fake-host"));
    }
}
