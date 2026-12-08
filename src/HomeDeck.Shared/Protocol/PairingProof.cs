using System.Security.Cryptography;
using System.Text;

namespace HomeDeck.Shared.Protocol;

/// <summary>
/// Proves possession of a pairing token without sending it: an HMAC over the server's nonce and the client id.
/// Host and client both compute it, so the algorithm lives here only.
/// </summary>
public static class PairingProof
{
    /// <summary>Returns base64 HMAC-SHA256 keyed by the decoded token over the UTF-8 bytes of <c>nonce + "\n" + clientId</c>.</summary>
    /// <exception cref="FormatException"><paramref name="token"/> is not base64.</exception>
    public static string Compute(string token, string nonce, string clientId)
    {
        var key = Convert.FromBase64String(token);
        var message = Encoding.UTF8.GetBytes(nonce + "\n" + clientId);
        return Convert.ToBase64String(HMACSHA256.HashData(key, message));
    }
}
