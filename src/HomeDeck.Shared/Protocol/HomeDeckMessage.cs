using System.Text.Json.Serialization;
using HomeDeck.Shared.Models;

namespace HomeDeck.Shared.Protocol;

/// <summary>
/// Root of the wire protocol. Polymorphic serialization writes/reads a
/// <c>"type"</c> discriminator so we never need to author an envelope by hand.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(HelloMessage), "hello")]
[JsonDerivedType(typeof(WelcomeMessage), "welcome")]
[JsonDerivedType(typeof(PageMessage), "page")]
[JsonDerivedType(typeof(ButtonPressMessage), "press")]
[JsonDerivedType(typeof(StateUpdateMessage), "state")]
[JsonDerivedType(typeof(ErrorMessage), "error")]
public abstract record HomeDeckMessage;

/// <summary>Sent by the client immediately after connecting.</summary>
public sealed record HelloMessage(
    string ClientId,
    string ClientName,
    string ProtocolVersion) : HomeDeckMessage;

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
