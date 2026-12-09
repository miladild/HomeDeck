# Architecture

![HomeDeck components and how they connect](images/homedeck-architecture.png)

[Interactive version](architecture/homedeck-architecture.html): download the file and open it in a browser. GitHub shows its source, not the page.

## Projects

| Project | Role |
|---|---|
| `HomeDeck.Shared` | Models and wire messages used by both sides |
| `HomeDeck.Core` | Actions, pages, persistence, monitor setup logic, client connection |
| `HomeDeck.Server` | WebSocket server, pairing |
| `HomeDeck.Actions.BuiltIn` | The built-in actions |
| `HomeDeck.Platform.Windows` | Monitor control, key input, CPU reading |
| `HomeDeck.Host` | Windows app: server plus deck editor |
| `HomeDeck.Client` | Phone app |

Platform-neutral code stays in `Shared` and `Core`. Windows calls stay in `Platform.Windows`, behind interfaces defined in `Core`.

## A press, end to end

![Message order for pairing a phone and pressing a tile](images/pair-and-press.png)

[Interactive version](architecture/pair-and-press.html)

Phone taps and PC clicks both go through `DeckService`, which runs the tile's actions and raises one `Changed` event with the resulting page. The host listens to it to broadcast the page to phones and to redraw its own window.

## Wire protocol

JSON text messages over a WebSocket, each with a `type` field. Protocol version `0.2`.

| Type | Direction | Fields |
|---|---|---|
| `challenge` | PC to phone | `serverId`, `nonce` |
| `hello` | phone to PC | `clientId`, `clientName`, `protocolVersion`, `proof`, `pairingCode` |
| `paired` | PC to phone | `token` |
| `welcome` | PC to phone | `serverId`, `serverName`, `protocolVersion`, `pageId` |
| `page` | PC to phone | `page` |
| `press` | phone to PC | `buttonId` |
| `state` | PC to phone | `buttonId`, `stateId` (defined, not sent yet) |
| `error` | either | `code`, `description` |

`proof` is `base64(HMACSHA256(token, nonce + "\n" + clientId))`. See [security](security.md).

## Persistence

State is plain JSON files, written to a temporary file and then moved into place so that a crash cannot leave a half-written deck. There is no database.

## Design choices

- **One server inside the PC app.** Simple to run. It also means memory use is that of a MAUI desktop app, about 200 MB.
- **Trimmed pages on the wire.** Pages are small. `PhonePage` copies only what a phone draws or navigates by, so PC-only action parameters such as launch paths never leave the PC. The phone updates only the tiles that changed.
- **Monitor safety in the platform layer**, so no caller can bypass it.
