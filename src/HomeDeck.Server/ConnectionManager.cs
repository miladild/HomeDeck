using System.Collections.Concurrent;
using System.Net.WebSockets;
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

    /// <summary>
    /// Drops the live connections of one device, or of every device when <paramref name="clientId"/> is null.
    /// They stop receiving broadcasts at once and are closed. Never throws.
    /// </summary>
    public async Task DisconnectAsync(string? clientId)
    {
        var targets = _connections.Values
            .Where(c => clientId is null || c.ClientId == clientId)
            .ToArray();
        var removed = false;
        foreach (var connection in targets)
        {
            // Revoked before the close starts, so a press already queued on this socket cannot run.
            connection.Revoke();
            removed |= _connections.TryRemove(connection.Id, out _);
        }
        if (removed)
        {
            ConnectionsChanged?.Invoke(this, EventArgs.Empty);
        }

        await Task.WhenAll(targets.Select(async connection =>
        {
            try
            {
                await connection.CloseAsync(WebSocketCloseStatus.PolicyViolation).ConfigureAwait(false);
            }
            catch
            {
                // The connection loop tears it down anyway.
            }
        })).ConfigureAwait(false);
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
