<div align="center">

<img src="docs/images/logo.png" width="128" height="128" alt="HomeDeck logo">

# HomeDeck

**Turn your Android phone or Windows tablet into a button deck for your PC.**

Tap your phone to switch monitors, press hotkeys, control music or open apps.<br>
It runs over your home network. No account, no cloud.

![PC: Windows 10 or later](https://img.shields.io/badge/PC-Windows%2010%2B-0078D4)
![Phone: Android 5.0 or later](https://img.shields.io/badge/phone-Android%205.0%2B-3DDC84)
![Built with .NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![License: MIT](https://img.shields.io/badge/license-MIT-green)

[Quick start](#quick-start) · [How it works](#how-it-works) · [Limits](#know-this-first) · [Docs](#more-docs)

<img src="docs/images/demo.gif" alt="Animation of a phone being paired with the PC, then tapping through pages of buttons">

<br>

<a href="docs/media/demo.mp4"><img src="docs/media/demo-poster.png" width="640" alt="Play the 45-second demo video: pair a phone, open a page, add a button in the PC editor"></a>

<sub>▶ The 45-second demo video (captions, no sound). Step-by-step recordings are in the <a href="docs/setup.md">setup guide</a>.</sub>

</div>

## What you can do with it

- **Switch monitors.** Turn a screen on or off. Save which screens are on, such as "Work" or "Movie night", and get that back with one tap.
- **Press hotkeys.** Lock the PC, show the desktop, or send your own key combination.
- **Control media.** Play, pause, skip, change the volume or mute.
- **Open things.** Start a program, a file or a website.
- **Make it yours.** Add buttons and pages in the PC app, and give them names, icons and colors.
- **Use either screen.** The PC window and your phone show the same page and stay in step.

HomeDeck will not turn off your primary monitor, or the last one that is on.

![The monitor setups page on the PC and on the phone, with buttons for each monitor and two saved setups](docs/images/monitor-setups.png)

## How it works

### 1. Run the PC app

It shows your deck and waits for your phone. Everything your buttons do happens on this PC.

### 2. Pair your phone

Click **Pair phone** on the PC. Type the address it shows into the phone app, then the 6-digit code. You do this once.

![The PC shows a 6-digit pairing code and an address, and the phone has both typed in](docs/images/pairing.png)

### 3. Tap

Your deck is now on your phone. Tap a button and the PC does it.

![The same eight colored buttons in the HomeDeck window on the PC and in the app on the phone](docs/images/hero.png)

## Know this first

- You need a **Windows PC**, plus an **Android phone** or a **Windows tablet** on the **same network**.
- **The connection is not encrypted**, and the phone cannot check that it is really talking to your PC. Use HomeDeck only on a network you trust, never on public Wi-Fi. Read [what is and is not protected](docs/security.md).
- **There is no download yet.** No installer and no releases. You build it from source.
- It is an early project (version 0.1.0). The phone app has been tested on an Android emulator.
- The PC app must stay open while you use the phone.
- Using a Surface or another Windows tablet? [Build the tablet app](docs/setup.md#use-a-windows-tablet-instead-of-a-phone) with one command.

## Quick start

You need:

- Windows 10 (version 1809 or later) or Windows 11
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Android SDK and a JDK, to build the phone app (the ".NET MAUI" workload in Visual Studio installs both)
- A phone with Android 5.0 or later

**1. Get the code**

```powershell
git clone https://github.com/miladild/HomeDeck.git
cd HomeDeck
dotnet workload install maui
```

**2. Build the phone app**

```powershell
dotnet build src/HomeDeck.Client/HomeDeck.Client.csproj -c Release -f net10.0-android
```

This makes the file `src/HomeDeck.Client/bin/Release/net10.0-android/com.homedeck.client-Signed.apk`. Copy it to your phone, open it, and allow the install. If you use USB debugging, you can run this instead:

```powershell
adb install -r src/HomeDeck.Client/bin/Release/net10.0-android/com.homedeck.client-Signed.apk
```

**3. Start the PC app**

```powershell
dotnet run --project src/HomeDeck.Host/HomeDeck.Host.csproj -c Release
```

If Windows Firewall asks, allow HomeDeck on **private networks**.

**4. Pair**

1. On the PC, click **Pair phone**.
2. On the phone, type the address, for example `ws://192.168.1.20:8910/`, and tap **Connect**.
3. A code field appears. Type the code from the PC and tap **Connect** again.

A new deck starts small, with buttons such as Lock PC, Show desktop and Monitor setups. For media keys and app buttons like the ones in the pictures, [try the example deck](docs/setup.md#6-try-the-example-deck-optional).

Stuck? See [troubleshooting](docs/setup.md#troubleshooting).

## Under the hood

The PC app contains a small WebSocket server (port 8910 by default). The phone draws the page the PC sends and reports your taps. Your deck is saved as plain JSON files on the PC.

![Diagram: the phone app talks to a WebSocket server in the PC app, which checks pairing, runs actions through Windows and saves pages and monitor setups to JSON files](docs/images/homedeck-architecture.png)

## More docs

- [Setup](docs/setup.md): install, pair, firewall, settings, troubleshooting
- [Usage](docs/usage.md): editing the deck, all actions, monitor setups
- [Security](docs/security.md): what pairing protects and what it does not
- [Architecture](docs/architecture.md): the projects and the wire protocol
- [Development](docs/development.md): build, test, add your own action

## License

[MIT](LICENSE). The bundled fonts and the diagram viewer have their own terms, listed in the [third-party notices](THIRD_PARTY_NOTICES.md).
