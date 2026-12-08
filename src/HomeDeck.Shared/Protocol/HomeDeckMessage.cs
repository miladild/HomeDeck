using System.Text.Json.Serialization;
using HomeDeck.Shared.Models;

namespace HomeDeck.Shared.Protocol;

/// <summary>
/// Root of the wire protocol. Polymorphic serialization writes/reads a
/// <c>"type"</c> discriminator so we never need to author an envelope by hand.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(ChallengeMessage), "challenge")]
[JsonDerivedType(typeof(HelloMessage), "hello")]
[JsonDerivedType(typeof(PairedMessage), "paired")]
[JsonDerivedType(typeof(WelcomeMessage), "welcome")]
[JsonDerivedType(typeof(PageMessage), "page")]
[JsonDerivedType(typeof(ButtonPressMessage), "press")]
[JsonDerivedType(typeof(StateUpdateMessage), "state")]
[JsonDerivedType(typeof(ErrorMessage), "error")]
public abstract record HomeDeckMessage;

/// <summary>Server → client: first message on every socket. The client answers with a <see cref="HelloMessage"/>.</summary>
/// <param name="ServerId">Stable id of this host; clients key their pairing tokens by it.</param>
/// <param name="Nonce">Random bytes, base64. The client signs it with its token.</param>
public sealed record ChallengeMessage(string ServerId, string Nonce) : HomeDeckMessage;

/// <summary>
/// Sent by the client after the challenge. <paramref name="Proof"/> is <see cref="PairingProof"/> for a stored token;
/// <paramref name="PairingCode"/> is the six-digit code typed on the host, used only once.
/// </summary>
public sealed record HelloMessage(
    string ClientId,
    string ClientName,
    string ProtocolVersion,
    string? Proof = null,
    string? PairingCode = null) : HomeDeckMessage;

/// <summary>Server → client: this phone is paired now. Store the token; it is the only credential.</summary>
public sealed record PairedMessage(string Token) : HomeDeckMessage;

/// <summary>Server's reply to <see cref="HelloMessage"/>; tells the client which page to show.</summary>
public sealed record WelcomeMessage(
    string ServerId,
    string ServerName,
    string ProtocolVersion,
    string PageId) : HomeDeckMessage;

/// <summary>Pushes a full page definition to the client.</summary>
public sealed record PageMessage(Page Page) : HomeDeckMessage;

/// <summary>Client → server: user pressed this button.</summary>
public sealed record ButtonPressMessage(string ButtonId) : HomeDeckMessage;

/// <summary>Server → client: this button is now in this visual state.</summary>
public sealed record StateUpdateMessage(string ButtonId, string StateId) : HomeDeckMessage;

/// <summary>Either side reporting a problem; never fatal on its own.</summary>
public sealed record ErrorMessage(string Code, string Description) : HomeDeckMessage;
