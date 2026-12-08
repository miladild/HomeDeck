namespace HomeDeck.Shared.Protocol;

/// <summary>Values of <see cref="ErrorMessage.Code"/> that the client reacts to.</summary>
public static class ErrorCodes
{
    /// <summary>The phone is unknown or its proof was bad, and no pairing code was given.</summary>
    public const string PairingRequired = "pairing_required";

    /// <summary>A pairing code was given but it is wrong, or pairing is not open.</summary>
    public const string PairingFailed = "pairing_failed";

    /// <summary>The first message on a socket was not a hello.</summary>
    public const string ProtocolError = "protocol_error";
}
