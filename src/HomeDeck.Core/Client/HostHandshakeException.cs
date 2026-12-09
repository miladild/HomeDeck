namespace HomeDeck.Core.Client;

/// <summary>The host answered but the handshake did not complete. The message is meant to be shown to the user.</summary>
public sealed class HostHandshakeException : InvalidOperationException
{
    public HostHandshakeException(string message)
        : base(message)
    {
    }
}
