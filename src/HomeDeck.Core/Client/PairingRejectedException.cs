namespace HomeDeck.Core.Client;

/// <summary>The host refused this device. Retrying the same credentials will not help.</summary>
public sealed class PairingRejectedException : Exception
{
    public PairingRejectedException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    /// <summary>One of <c>HomeDeck.Shared.Protocol.ErrorCodes</c> pairing values.</summary>
    public string Code { get; }
}
