# HomeDeck

Turn an Android phone into a button deck for your Windows PC: switch monitors, send hotkeys, control media and launch apps, over your own network.

![The HomeDeck window on a PC next to the same deck on a phone](docs/images/hero.png)

## Features

- **One deck, two screens.** The PC window and every paired phone show the same page and follow each other.
- **Monitor control.** Turn monitors on and off, save the current arrangement and bring it back with one tap. The primary monitor and the last active monitor are never turned off.
- **Hotkeys, media keys and app launching** from any tile.
- **Pairing.** A phone must be paired with a one-time 6-digit code before it can see or press anything.
- **Quick to recover.** The phone reconnects on its own after the PC restarts or the app returns to the foreground.
- **Local only.** No account and no cloud service. The server refuses peers from outside private network ranges.

## Quick start

You need Windows 10 (1809) or later, the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) with the MAUI workload, and an Android phone (Android 5.0 or later).

```powershell
git clone https://github.com/miladild/HomeDeck.git
cd HomeDeck
dotnet workload install maui

# PC app (server and editor)
dotnet run --project src/HomeDeck.Host/HomeDeck.Host.csproj -c Release

# Phone app (produces an APK you can install)
dotnet build src/HomeDeck.Client/HomeDeck.Client.csproj -c Release -f net10.0-android
```

Then click **Pair phone** on the PC, and enter the address and code on the phone.

The [setup guide](docs/setup.md) covers the Android SDK, installing the APK, the Windows firewall and troubleshooting.

## Screenshots

| Pairing a phone | Monitor setups |
|---|---|
| ![The pairing window on the PC and the code field on the phone](docs/images/pairing.png) | ![The monitor setups page on the PC and on the phone](docs/images/monitor-setups.png) |

## How it works

![HomeDeck components and how they connect](docs/images/homedeck-architecture.png)

The PC app hosts a WebSocket server on port 8910 by default (set `HOMEDECK_PORT` to use another port; see the [setup guide](docs/setup.md#settings)). The phone draws the page the server sends and reports taps. All actions run on the PC. See [architecture](docs/architecture.md).

## Documentation

| Guide | Contents |
|---|---|
| [Setup](docs/setup.md) | Install, pair, firewall, troubleshooting |
| [Usage](docs/usage.md) | Editing the deck, actions, monitor setups |
| [Security](docs/security.md) | What pairing protects and what it does not |
| [Architecture](docs/architecture.md) | Projects, diagrams, wire protocol |
| [Development](docs/development.md) | Building, testing, adding an action |

## Status

HomeDeck is an early project (0.1.0). Known limits:

- The PC app is Windows only. The phone app has been tested on an Android emulator.
- Traffic is plain `ws://` without encryption. Use it on a network you trust.
- The editor can assign only actions that take no parameters. Hotkey and launch tiles are added in [`pages.json`](docs/usage.md#hotkey-and-launch-tiles).
- There is no installer or published release. You build it yourself.

## License

HomeDeck is released under the [MIT License](LICENSE).

Bundled fonts and the diagram viewer have their own licenses, listed in [third-party notices](THIRD_PARTY_NOTICES.md).
