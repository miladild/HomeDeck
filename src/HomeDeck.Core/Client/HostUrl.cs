using System.Diagnostics.CodeAnalysis;

namespace HomeDeck.Core.Client;

/// <summary>Turns what a user types into the host's WebSocket address.</summary>
public static class HostUrl
{
    /// <summary>The port the PC app listens on unless it was changed. Used when an address names neither scheme nor port.</summary>
    public const int DefaultPort = 8910;

    public const string InvalidMessage = "That is not a PC address. Type it as the PC app shows it, for example 192.168.1.20:8910";

    /// <summary>Accepts <c>ws://</c> and <c>wss://</c> addresses, and bare ones such as <c>192.168.1.20:8910</c>.</summary>
    public static bool TryNormalize(string? text, [NotNullWhen(true)] out Uri? url)
    {
        url = null;
        var value = text?.Trim();
        if (string.IsNullOrEmpty(value) || value.Any(char.IsWhiteSpace))
        {
            return false;
        }

        var hasScheme = value.Contains("://", StringComparison.Ordinal);
        if (!Uri.TryCreate(hasScheme ? value : "ws://" + value, UriKind.Absolute, out var parsed)
            || parsed.Scheme is not ("ws" or "wss")
            || parsed.Host.Length == 0
            || parsed.UserInfo.Length > 0)
        {
            return false;
        }

        url = hasScheme || NamesPort(value) ? parsed : new UriBuilder(parsed) { Port = DefaultPort }.Uri;
        return true;
    }

    // Read from the text, because Uri cannot tell a typed ":80" from no port at all.
    private static bool NamesPort(string bare)
    {
        var end = bare.IndexOfAny(['/', '?', '#']);
        var authority = end < 0 ? bare : bare[..end];
        return authority.LastIndexOf(':') > authority.LastIndexOf(']');
    }
}
