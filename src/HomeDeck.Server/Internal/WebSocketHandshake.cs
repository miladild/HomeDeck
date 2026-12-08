using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;

namespace HomeDeck.Server.Internal;

/// <summary>
/// Minimal RFC 6455 server-side WebSocket handshake on top of a raw TCP stream.
/// Lets us host WebSockets without HttpListener (no URL ACL) or Kestrel (no extra runtime).
/// </summary>
internal static class WebSocketHandshake
{
    private const string WebSocketGuid = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";

    public static async Task<WebSocket?> AcceptAsync(TcpClient tcpClient, CancellationToken cancellationToken)
    {
        var stream = tcpClient.GetStream();
        var headers = await ReadHeadersAsync(stream, cancellationToken).ConfigureAwait(false);
        if (headers is null)
        {
            return null;
        }

        if (!headers.TryGetValue("Sec-WebSocket-Key", out var key) ||
            !headers.TryGetValue("Upgrade", out var upgrade) ||
            !upgrade.Equals("websocket", StringComparison.OrdinalIgnoreCase))
        {
            await WriteAsync(stream, "HTTP/1.1 400 Bad Request\r\n\r\n", cancellationToken).ConfigureAwait(false);
            return null;
        }

        // Browsers always send Origin; native clients do not. Refuse web pages.
        if (headers.ContainsKey("Origin"))
        {
            await WriteAsync(stream, "HTTP/1.1 403 Forbidden\r\nConnection: close\r\nContent-Length: 0\r\n\r\n", cancellationToken).ConfigureAwait(false);
            return null;
        }

        var accept = ComputeAccept(key);
        var response =
            "HTTP/1.1 101 Switching Protocols\r\n" +
            "Upgrade: websocket\r\n" +
            "Connection: Upgrade\r\n" +
            $"Sec-WebSocket-Accept: {accept}\r\n\r\n";
        await WriteAsync(stream, response, cancellationToken).ConfigureAwait(false);

        return WebSocket.CreateFromStream(stream, new WebSocketCreationOptions
        {
            IsServer = true,
            KeepAliveInterval = TimeSpan.FromSeconds(10),
            KeepAliveTimeout = TimeSpan.FromSeconds(10),
        });
    }

    private static async Task<Dictionary<string, string>?> ReadHeadersAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        using var ms = new MemoryStream();
        var buffer = new byte[1024];
        while (true)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                return null;
            }
            ms.Write(buffer, 0, read);
            // RFC 7230: headers terminate with CRLF CRLF
            if (EndsWithDoubleCrLf(ms))
            {
                break;
            }
            if (ms.Length > 8192)
            {
                return null;
            }
        }

        var text = Encoding.ASCII.GetString(ms.ToArray());
        var lines = text.Split("\r\n");
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 1; i < lines.Length; i++)
        {
            var line = lines[i];
            if (string.IsNullOrEmpty(line))
            {
                break;
            }
            var colon = line.IndexOf(':');
            if (colon <= 0)
            {
                continue;
            }
            var name = line[..colon].Trim();
            var value = line[(colon + 1)..].Trim();
            headers[name] = value;
        }
        return headers;
    }

    private static bool EndsWithDoubleCrLf(MemoryStream ms)
    {
        if (ms.Length < 4)
        {
            return false;
        }
        var span = ms.GetBuffer().AsSpan(0, (int)ms.Length);
        return span[^4] == (byte)'\r' && span[^3] == (byte)'\n' && span[^2] == (byte)'\r' && span[^1] == (byte)'\n';
    }

    private static Task WriteAsync(NetworkStream stream, string payload, CancellationToken cancellationToken)
    {
        var bytes = Encoding.ASCII.GetBytes(payload);
        return stream.WriteAsync(bytes, cancellationToken).AsTask();
    }

    private static string ComputeAccept(string key)
    {
        var hash = SHA1.HashData(Encoding.ASCII.GetBytes(key + WebSocketGuid));
        return Convert.ToBase64String(hash);
    }
}
