using System.Net;
using System.Net.Sockets;
using HomeDeck.Core.Client;
using HomeDeck.Server.Pairing;
using HomeDeck.Shared.Protocol;

namespace HomeDeck.Networking.Tests;

/// <summary>Connecting to a host paired before, when the host is not there yet.</summary>
public class KeepConnectingTests : IDisposable
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    private readonly string _dataDirectory = Path.Combine(Path.GetTempPath(), "homedeck-keep-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dataDirectory, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort: the temp folder is cleared eventually.
        }
    }

    private static Uri UrlFor(int port) => new($"ws://127.0.0.1:{port}/");

    private static TaskCompletionSource<T> Signal<T>() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private static Task WaitForState(HomeDeckClientConnection client, ConnectionState wanted)
    {
        var reached = Signal<bool>();
        client.StateChanged += (_, state) =>
        {
            if (state == wanted)
            {
                reached.TrySetResult(true);
            }
        };
        if (client.State == wanted)
        {
            reached.TrySetResult(true);
        }
        return reached.Task.WaitAsync(Limit);
    }

    /// <summary>Pairs <paramref name="store"/> with a host, then stops that host and returns its port.</summary>
    private async Task<int> PairThenStopHostAsync(MemoryPairingStore store)
    {
        var pairing = new PairingService(_dataDirectory);
        await using var server = await TestServer.StartAsync(pairing);
        await using var client = new HomeDeckClientConnection(store);
        await client.ConnectAsync(UrlFor(server.Port), "test", pairing.OpenPairing(), CancellationToken.None).WaitAsync(Limit);
        return server.Port;
    }

    [Fact]
    public async Task Connects_once_the_host_starts()
    {
        var store = new MemoryPairingStore();
        var port = await PairThenStopHostAsync(store);
        await using var client = new HomeDeckClientConnection(store);
        var failed = Signal<Exception>();
        client.AttemptFailed += (_, ex) => failed.TrySetResult(ex);

        await client.KeepConnectingAsync(UrlFor(port), "test").WaitAsync(Limit);
        await failed.Task.WaitAsync(Limit);
        Assert.NotEqual(ConnectionState.Connected, client.State);

        await using var server = await TestServer.StartAsync(new PairingService(_dataDirectory), port);
        await WaitForState(client, ConnectionState.Connected);
    }

    [Fact]
    public async Task Refusal_ends_the_attempts()
    {
        await using var server = await TestServer.StartAsync(new PairingService(_dataDirectory));
        await using var client = new HomeDeckClientConnection(new MemoryPairingStore());
        var rejected = Signal<PairingRejectedException>();
        client.PairingRejected += (_, ex) => rejected.TrySetResult(ex);

        await client.KeepConnectingAsync(UrlFor(server.Port), "test").WaitAsync(Limit);

        Assert.Equal(ErrorCodes.PairingRequired, (await rejected.Task.WaitAsync(Limit)).Code);
        Assert.Equal(ConnectionState.Disconnected, client.State);
    }

    [Fact]
    public async Task Disconnect_ends_the_attempts()
    {
        var port = await PairThenStopHostAsync(new MemoryPairingStore());
        await using var client = new HomeDeckClientConnection(new MemoryPairingStore());
        await client.KeepConnectingAsync(UrlFor(port), "test").WaitAsync(Limit);

        await client.DisconnectAsync().WaitAsync(Limit);
        using var listener = new TcpListener(IPAddress.Loopback, port);
        listener.Start();
        using var wait = new CancellationTokenSource(TimeSpan.FromSeconds(2));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await listener.AcceptTcpClientAsync(wait.Token));
        Assert.Equal(ConnectionState.Disconnected, client.State);
    }

    [Fact]
    public async Task Suspend_pauses_the_attempts_and_resume_restarts_them()
    {
        var store = new MemoryPairingStore();
        var port = await PairThenStopHostAsync(store);
        await using var client = new HomeDeckClientConnection(store);
        await client.KeepConnectingAsync(UrlFor(port), "test").WaitAsync(Limit);

        await client.SuspendAsync().WaitAsync(Limit);
        await using var server = await TestServer.StartAsync(new PairingService(_dataDirectory), port);
        await Task.Delay(TimeSpan.FromSeconds(1));
        Assert.Equal(ConnectionState.Disconnected, client.State);

        client.Resume();
        await WaitForState(client, ConnectionState.Connected);
    }

    [Fact]
    public async Task Resume_during_a_long_backoff_reconnects_without_waiting_it_out()
    {
        var store = new MemoryPairingStore();
        var port = await PairThenStopHostAsync(store);
        await using var client = new HomeDeckClientConnection(store);

        // After the fourth failed attempt the loop backs off for four seconds.
        var failures = 0;
        var fourth = Signal<bool>();
        client.AttemptFailed += (_, _) =>
        {
            if (Interlocked.Increment(ref failures) == 4)
            {
                fourth.TrySetResult(true);
            }
        };
        await client.KeepConnectingAsync(UrlFor(port), "test").WaitAsync(Limit);
        await fourth.Task.WaitAsync(Limit);
        // The loop logs the failure and then starts waiting. Give it a moment to reach that wait.
        await Task.Delay(TimeSpan.FromMilliseconds(200));

        await client.SuspendAsync().WaitAsync(Limit);
        await using var server = await TestServer.StartAsync(new PairingService(_dataDirectory), port);
        client.Resume();

        // Well under the four-second backoff, so a wait on the stale signal fails this.
        await WaitForState(client, ConnectionState.Connected).WaitAsync(TimeSpan.FromSeconds(3));
    }
}
