namespace HomeDeck.Core.Client;

/// <summary>Keeps this device's id and the pairing token it holds for each host.</summary>
public interface IPairingStore
{
    /// <summary>Stable id that identifies this device to every host.</summary>
    string ClientId { get; }

    /// <summary>The token for <paramref name="serverId"/>, or null when this device is not paired with that host.</summary>
    Task<string?> GetTokenAsync(string serverId);

    Task SaveTokenAsync(string serverId, string token);
}
