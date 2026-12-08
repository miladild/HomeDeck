namespace HomeDeck.Server.Pairing;

/// <summary>A phone that may press tiles. The token is deliberately absent: it never leaves the store.</summary>
public sealed record PairedDevice(string ClientId, string Name, DateTimeOffset PairedAtUtc);
