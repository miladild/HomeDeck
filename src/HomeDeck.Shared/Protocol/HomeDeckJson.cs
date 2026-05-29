using System.Text.Json;

namespace HomeDeck.Shared.Protocol;

/// <summary>
/// Single JSON serializer configuration shared by host and client so the wire
/// format stays in lockstep.
/// </summary>
public static class HomeDeckJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false,
        PropertyNameCaseInsensitive = true,
    };
}
