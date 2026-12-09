# Security

HomeDeck lets a phone run actions on your PC, so it is worth knowing exactly what protects it.

## Pairing

- The PC accepts a new phone only after you click **Pair phone**. That opens a window of 2 minutes with a random 6-digit code.
- A code pairs one phone. Five wrong codes close the window.
- On success the PC creates a random 256-bit token for that phone. The phone keeps it in the platform's secure storage, or in the app's private preferences if that storage is unavailable.
- On every later connection the PC sends a random challenge and the phone answers with an HMAC-SHA256 of it. The token is not sent again.
- A socket that has not proved it is paired receives no pages and cannot press anything. It is dropped if it stays silent.
- Removing a phone disconnects it immediately.

## Other limits in the server

- Peers must come from loopback, private, link-local or carrier-grade NAT address ranges.
- Requests that carry a browser `Origin` header are refused, so a web page cannot drive your deck.
- Messages are capped at 64 KB, and handshakes and sends time out.
- The page sent to a phone holds its name and grid and, for each tile, the id, position, title, icon, color, display flags, action ids and the target of open-page actions. Other action parameters, such as launch paths and arguments, are not in it, though the message for a failed press can name the hotkey or monitor involved.

## What it does not protect against

- **There is no encryption, and the phone does not verify the PC.** The connection is plain `ws://`. Someone who can capture traffic on your network can read page contents, and the token if they capture the moment of pairing. Someone who can alter or redirect traffic can take control of the deck without being paired, and run any tile.
- **The token is stored unencrypted on the PC** in `%LOCALAPPDATA%\HomeDeck\paired-devices.json`. Anything running as your user can read it.
- **A paired phone can run every tile**, including launch and monitor tiles.

Use HomeDeck on a network you trust. Do not forward the HomeDeck port (8910 by default) to the internet, and do not use it on public Wi-Fi.
