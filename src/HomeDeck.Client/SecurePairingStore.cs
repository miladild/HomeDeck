using System.Diagnostics;
using HomeDeck.Core.Client;

namespace HomeDeck.Client;

/// <summary>
/// This phone's identity and its pairing tokens. Tokens live in the platform secure storage. When that
/// storage is unavailable they fall back to preferences; Android backup is off, so neither copy leaves the device.
/// </summary>
public sealed class SecurePairingStore : IPairingStore
{
    private const string ClientIdKey = "client_id";
    private const string TokenPrefix = "pair_";

    public SecurePairingStore()
    {
        ClientId = LoadOrCreateClientId();
    }

    public string ClientId { get; }

    public async Task<string?> GetTokenAsync(string serverId)
    {
        var key = TokenPrefix + serverId;
        try
        {
            var stored = await SecureStorage.Default.GetAsync(key);
            if (!string.IsNullOrEmpty(stored))
            {
                return stored;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Secure storage unavailable, reading preferences: {ex.Message}");
        }

        var fallback = Preferences.Default.Get(key, string.Empty);
        return fallback.Length > 0 ? fallback : null;
    }

    public async Task SaveTokenAsync(string serverId, string token)
    {
        var key = TokenPrefix + serverId;
        try
        {
            await SecureStorage.Default.SetAsync(key, token);
            Preferences.Default.Remove(key);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Secure storage unavailable, saving to preferences: {ex.Message}");
            Preferences.Default.Set(key, token);
        }
    }

    private static string LoadOrCreateClientId()
    {
        var existing = Preferences.Default.Get(ClientIdKey, string.Empty);
        if (existing.Length > 0)
        {
            return existing;
        }

        var created = Guid.NewGuid().ToString("N");
        Preferences.Default.Set(ClientIdKey, created);
        return created;
    }
}
