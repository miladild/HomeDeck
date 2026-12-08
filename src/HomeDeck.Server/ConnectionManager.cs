using System.Collections.Concurrent;
using System.Text.Json;
using HomeDeck.Shared.Protocol;

namespace HomeDeck.Server;

/// <summary>
/// Tracks active connections and lets the host broadcast updates (e.g. button state changes).
/// </summary>
public sealed class ConnectionManager
{
    private readonly ConcurrentDictionary<string, HomeDeckConnection> _connections = new(StringComparer.Ordinal);

    /// <summary>Fired after a client connects or disconnects.</summary>
    public event EventHandler? ConnectionsChanged;

    public int Count => _connections.Count;

    public IReadOnlyCollection<HomeDeckConnection> Connections => _connections.Values.ToArray();

    internal void Add(HomeDeckConnection connection)
    {
        _connections[connection.Id] = connection;
        ConnectionsChanged?.Invoke(this, EventArgs.Empty);
    }

    internal void Remove(HomeDeckConnection connection)
    {
        if (_connections.TryRemove(connection.Id, out _))
            ConnectionsChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task BroadcastAsync(HomeDeckMessage message, CancellationToken cancellationToken)
    {
        var snapshot = _connections.Values.ToArray();
        if (snapshot.Length == 0)
        {
            return;
        }
        var payload = JsonSerializer.SerializeToUtf8Bytes(message, HomeDeckJson.Options);
        var tasks = new List<Task>(snapshot.Length);
        foreach (var connection in snapshot)
        {
            tasks.Add(SafeSendAsync(connection, payload, cancellationToken));
        }
        await Task.WhenAll(tasks).ConfigureAwait(false);
    }

    private static async Task SafeSendAsync(HomeDeckConnection connection, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken)
    {
        try
        {
            await connection.SendAsync(payload, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // Failure is fine here; the per-connection loop will tear it down.
        }
    }
}
