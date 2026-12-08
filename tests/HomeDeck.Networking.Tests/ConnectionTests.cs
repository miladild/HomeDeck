using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using HomeDeck.Core.Client;
using HomeDeck.Server;
using HomeDeck.Shared.Models;
using HomeDeck.Shared.Protocol;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace HomeDeck.Networking.Tests;

public class ConnectionTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(15);

    private sealed class PageHandler : IConnectionHandler
    {
        public Task OnConnectedAsync(HomeDeckConnection connection, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task OnMessageAsync(HomeDeckConnection connection, HomeDeckMessage message, CancellationToken cancellationToken)
            => message switch
            {
                HelloMessage => connection.SendAsync(new PageMessage(new Page("home", "Home", 1, 1, [])), cancellationToken),
                ButtonPressMessage press => connection.SendAsync(new ErrorMessage("pressed", press.ButtonId), cancellationToken),
                _ => Task.CompletedTask,
            };

        public Task OnDisconnectedAsync(HomeDeckConnection connection, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private static async Task<HomeDeckServer> StartServerAsync(int port = 0)
    {
        var options = new HomeDeckServerOptions { Port = port, ListenAddress = IPAddress.Loopback };
        var server = new HomeDeckServer(Options.Create(options), new PageHandler(), new ConnectionManager(), NullLogger<HomeDeckServer>.Instance);
        await server.StartAsync(CancellationToken.None);
        return server;
    }

    private static Uri UrlFor(int port) => new($"ws://127.0.0.1:{port}/");

    private static TaskCompletionSource<T> Signal<T>() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    [Fact]
    public async Task Hello_receives_page_and_press_reaches_server()
    {
        await using var server = await StartServerAsync();
        await using var client = new HomeDeckClientConnection();
        var page = Signal<Page>();
        var error = Signal<ErrorMessage>();
        client.PageReceived += (_, p) => page.TrySetResult(p);
        client.ErrorReceived += (_, e) => error.TrySetResult(e);

        Assert.False(await client.PressAsync("early", CancellationToken.None));
        await client.ConnectAsync(UrlFor(server.BoundPort), "test", CancellationToken.None).WaitAsync(Limit);

        Assert.Equal(ConnectionState.Connected, client.State);
        Assert.Equal("home", (await page.Task.WaitAsync(Limit)).Id);
        Assert.True(await client.PressAsync("b1", CancellationToken.None));
        Assert.Equal("b1", (await error.Task.WaitAsync(Limit)).Description);
    }

    [Fact]
    public async Task Origin_header_is_rejected()
    {
        await using var server = await StartServerAsync();
        using var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("Origin", "http://evil.example");
        socket.Options.CollectHttpResponseDetails = true;
        using var timeout = new CancellationTokenSource(Limit);

        await Assert.ThrowsAsync<WebSocketException>(() => socket.ConnectAsync(UrlFor(server.BoundPort), timeout.Token));

        Assert.Equal(HttpStatusCode.Forbidden, socket.HttpStatusCode);
    }

    [Fact]
    public async Task Oversized_message_closes_with_MessageTooBig()
    {
        await using var server = await StartServerAsync();
        using var socket = new ClientWebSocket();
        using var timeout = new CancellationTokenSource(Limit);
        await socket.ConnectAsync(UrlFor(server.BoundPort), timeout.Token);

        await socket.SendAsync(new ArraySegment<byte>(new byte[64 * 1024 + 1]), WebSocketMessageType.Text, true, timeout.Token);
        var result = await socket.ReceiveAsync(new ArraySegment<byte>(new byte[256]), timeout.Token);

        Assert.Equal(WebSocketMessageType.Close, result.MessageType);
        Assert.Equal(WebSocketCloseStatus.MessageTooBig, result.CloseStatus);
    }

    [Fact]
    public async Task Reconnects_after_server_restart()
    {
        var server = await StartServerAsync();
        var port = server.BoundPort;
        await using var client = new HomeDeckClientConnection();
        await client.ConnectAsync(UrlFor(port), "test", CancellationToken.None).WaitAsync(Limit);
        var reconnecting = Signal<bool>();
        var reconnected = Signal<bool>();
        client.StateChanged += (_, state) =>
        {
            if (state == ConnectionState.Reconnecting) reconnecting.TrySetResult(true);
            if (state == ConnectionState.Connected) reconnected.TrySetResult(true);
        };

        await server.DisposeAsync();
        await reconnecting.Task.WaitAsync(Limit);
        await using var restarted = await StartServerAsync(port);

        await reconnected.Task.WaitAsync(Limit);
    }

    [Fact]
    public async Task Suspend_drops_and_Resume_reconnects()
    {
        await using var server = await StartServerAsync();
        await using var client = new HomeDeckClientConnection();
        await client.ConnectAsync(UrlFor(server.BoundPort), "test", CancellationToken.None).WaitAsync(Limit);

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
        var server = await StartServerAsync();
        var port = server.BoundPort;
        await using var client = new HomeDeckClientConnection();
        await client.ConnectAsync(UrlFor(port), "test", CancellationToken.None).WaitAsync(Limit);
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
        var server = await StartServerAsync();
        var port = server.BoundPort;
        await server.DisposeAsync();
        await using var client = new HomeDeckClientConnection();

        await Assert.ThrowsAnyAsync<Exception>(() => client.ConnectAsync(UrlFor(port), "test", CancellationToken.None).WaitAsync(Limit));

        Assert.Equal(ConnectionState.Disconnected, client.State);
    }

    [Fact]
    public async Task Start_throws_when_port_is_taken()
    {
        await using var server = await StartServerAsync();

        await Assert.ThrowsAsync<SocketException>(() => StartServerAsync(server.BoundPort));
    }
}
