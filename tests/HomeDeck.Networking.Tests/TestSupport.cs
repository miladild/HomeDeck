using System.Collections.Concurrent;
using System.Net;
using HomeDeck.Core.Client;
using HomeDeck.Server;
using HomeDeck.Server.Pairing;
using HomeDeck.Shared.Models;
using HomeDeck.Shared.Protocol;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace HomeDeck.Networking.Tests;

/// <summary>Answers hello with a welcome and page, as the host does, and records every press that reaches the application layer.</summary>
internal sealed class RecordingHandler : IConnectionHandler
{
    private readonly ConcurrentQueue<string> _presses = new();

    public IReadOnlyCollection<string> Presses => _presses.ToArray();

    /// <summary>Optional stand-in for a slow action; runs after the press is recorded.</summary>
    public Func<string, Task>? PressHook { get; set; }

    public Task OnConnectedAsync(HomeDeckConnection connection, CancellationToken cancellationToken) => Task.CompletedTask;

    public async Task OnMessageAsync(HomeDeckConnection connection, HomeDeckMessage message, CancellationToken cancellationToken)
    {
        switch (message)
        {
            case HelloMessage:
                await connection.SendAsync(new WelcomeMessage("server", "Test", ProtocolVersion.Current, "home"), cancellationToken);
                await connection.SendAsync(new PageMessage(new Page("home", "Home", 1, 1, [])), cancellationToken);
                break;
            case ButtonPressMessage press:
                _presses.Enqueue(press.ButtonId);
                if (PressHook is not null)
                {
                    await PressHook(press.ButtonId);
                }
                await connection.SendAsync(new ErrorMessage("pressed", press.ButtonId), cancellationToken);
                break;
        }
    }

    public Task OnDisconnectedAsync(HomeDeckConnection connection, CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>In-memory pairing store for a simulated phone. Each instance is one device identity.</summary>
internal sealed class MemoryPairingStore : IPairingStore
{
    private readonly Dictionary<string, string> _tokens = new(StringComparer.Ordinal);
    private readonly object _sync = new();

    public string ClientId { get; } = Guid.NewGuid().ToString("N");

    public Task<string?> GetTokenAsync(string serverId)
    {
        lock (_sync)
        {
            string? token = _tokens.GetValueOrDefault(serverId);
            return Task.FromResult(token);
        }
    }

    public Task SaveTokenAsync(string serverId, string token)
    {
        lock (_sync)
        {
            _tokens[serverId] = token;
        }
        return Task.CompletedTask;
    }
}

/// <summary>A clock the test moves forward by hand.</summary>
internal sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}

/// <summary>A real server on loopback with its pairing service, connection manager and recording handler.</summary>
internal sealed class TestServer : IAsyncDisposable
{
    private readonly HomeDeckServer _server;

    private TestServer(HomeDeckServer server, PairingService pairing, ConnectionManager connections, RecordingHandler handler)
    {
        _server = server;
        Pairing = pairing;
        Connections = connections;
        Handler = handler;
    }

    public PairingService Pairing { get; }

    public ConnectionManager Connections { get; }

    public RecordingHandler Handler { get; }

    public int Port => _server.BoundPort;

    public static async Task<TestServer> StartAsync(PairingService pairing, int port = 0, TimeSpan? handshakeTimeout = null)
    {
        var handler = new RecordingHandler();
        var connections = new ConnectionManager();
        var options = new HomeDeckServerOptions
        {
            Port = port,
            ListenAddress = IPAddress.Loopback,
            ServerId = pairing.ServerId,
            HandshakeTimeout = handshakeTimeout ?? TimeSpan.FromSeconds(5),
        };
        var server = new HomeDeckServer(
            Options.Create(options), handler, connections, pairing, NullLogger<HomeDeckServer>.Instance);
        await server.StartAsync(CancellationToken.None);
        return new TestServer(server, pairing, connections, handler);
    }

    public ValueTask DisposeAsync() => _server.DisposeAsync();
}
