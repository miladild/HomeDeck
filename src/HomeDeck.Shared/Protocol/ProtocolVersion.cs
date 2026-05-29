namespace HomeDeck.Shared.Protocol;

/// <summary>
/// Wire-level protocol version. Bump only when the JSON shape changes
/// in a non-backwards-compatible way.
/// </summary>
public static class ProtocolVersion
{
    public const string Current = "0.1";
}
