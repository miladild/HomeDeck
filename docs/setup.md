# Setup guide

## 1. Requirements

| Item | Needed for |
|---|---|
| Windows 10 version 1809 or later, or Windows 11 | PC app |
| [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) | Both |
| .NET MAUI workload | Both |
| Android SDK and a JDK (Visual Studio's ".NET MAUI" workload installs both) | Phone app |
| Android 5.0 or later | Phone |
| PC and phone on the same local network | Connecting |

Install the workload once:

```powershell
dotnet workload install maui
```

## 2. Get the code

```powershell
git clone https://github.com/miladild/HomeDeck.git
cd HomeDeck
```

## 3. Start the PC app

```powershell
dotnet run --project src/HomeDeck.Host/HomeDeck.Host.csproj -c Release
```

![A terminal cloning the repository and starting the PC app with dotnet run](media/setup-get-and-run.gif)

The window shows your deck. The server listens on TCP port **8910**, or on the port set in `HOMEDECK_PORT` (see [Settings](#settings)).

When Windows Firewall asks, allow HomeDeck on **private networks**. If you dismissed the prompt, add the rule from an administrator PowerShell:

```powershell
New-NetFirewallRule -DisplayName "HomeDeck" -Direction Inbound -Protocol TCP -LocalPort 8910 -Action Allow -Profile Private
```

If you set `HOMEDECK_PORT`, put that port in place of `8910` in the command.

## 4. Install the phone app

Build the APK:

```powershell
dotnet build src/HomeDeck.Client/HomeDeck.Client.csproj -c Release -f net10.0-android
```

The signed APK is at:

```text
src/HomeDeck.Client/bin/Release/net10.0-android/com.homedeck.client-Signed.apk
```

![A terminal building the Android app and installing it on a phone with adb install](media/setup-build-phone-app.gif)

The recording shows a repeat build, which takes a few seconds. Your first build downloads Android build tools and takes several minutes.

It is signed with a local development key, which is enough for installing it yourself. Install it either way:

- **USB:** enable Developer options and USB debugging on the phone, then run `adb install -r <path to the APK>`.
- **Copy the file:** send the APK to the phone, open it, and allow installing from that source.

## 5. Pair the phone

1. On the PC, click **Pair phone**. A 6-digit code and one or more addresses appear.
2. On the phone, enter the address the PC shows, for example `192.168.1.20:8910`, and tap **Connect**. The `ws://` part is optional. If you leave out the port, 8910 is used, so type your port if you changed it.
3. The phone says it is not paired and shows a **Pairing code** field. Enter the code and tap **Connect** again.

![Recording: tapping Connect on the phone, clicking Pair phone on the PC, typing the code, and the deck appearing on the phone](media/setup-pair-phone.gif)

![The pairing window on the PC and the code field on the phone](images/pairing.png)

The recording was made with an Android emulator, and the address in it (`192.168.1.20`) is an example. On your phone, type the address your PC shows.

The code works for one phone and expires after two minutes. After five wrong codes the pairing window closes; click **New code**.

From then on the phone connects by itself when you open the app. If the PC app is not running, the phone keeps retrying in the background and connects once it starts. Tap **Disconnect** on the phone to stop this; it stays stopped the next time you open the app, until you tap **Connect** again.

To remove a phone, click **Pair phone** and choose **Remove** next to its name. It is disconnected immediately.

### Use a Windows tablet instead of a phone

A Surface or other Windows tablet can be the deck. Build it on your PC:

```powershell
./scripts/publish-tablet.ps1 -Architecture x64     # Intel or AMD processor
./scripts/publish-tablet.ps1 -Architecture arm64   # Snapdragon (ARM) processor
```

On the tablet, **Settings > System > About > System type** says which processor it has.

Copy the zip from the `artifacts` folder to the tablet, unzip it and run `HomeDeck.Client.exe`. Nothing else needs installing. Windows may warn that the publisher is unknown, because the app is not signed: choose **More info**, then **Run anyway**.

Pair it the same way as a phone, with **Pair phone** on the PC.

## 6. Try the example deck (optional)

A new install starts with a smaller default deck: a Home page with Pages, Settings, Monitor setups, Lock PC and Show desktop tiles. The screenshots in these docs show the example deck instead.

[`examples/pages.json`](examples/pages.json) adds media keys, app launchers and a monitor setups tile. Close the PC app first, then run the commands below from the repository root. If you already have a deck, it is copied to `pages.backup.json`; if that backup already exists, it is copied to `pages.backup-1.json`, then `pages.backup-2.json`, and so on. No backup is ever overwritten.

```powershell
$data = "$env:LOCALAPPDATA\HomeDeck"
New-Item -ItemType Directory -Force $data | Out-Null
if (Test-Path "$data\pages.json") {
    $backup = "$data\pages.backup.json"
    $n = 1
    while (Test-Path $backup) { $backup = "$data\pages.backup-$n.json"; $n++ }
    Copy-Item "$data\pages.json" $backup
}
Copy-Item docs\examples\pages.json "$data\pages.json" -Force
```

To go back to your own deck, close the PC app and copy the backup you want over `pages.json`.

## Where your data is stored

Everything is in `%LOCALAPPDATA%\HomeDeck`:

| File | Contents |
|---|---|
| `pages.json` | Your pages and tiles |
| `monitor-setups.json` | Saved monitor setups and monitor names |
| `paired-devices.json` | Paired phones and their secrets. Do not share it |

A `pages.json` that is missing some values, or has properties HomeDeck does not use, still loads. Before HomeDeck first saves over such a file, it copies the original to `pages.original.bak.json` (or `pages.v1.bak.json` for the oldest format). Copies are never overwritten.

## Settings

Both settings are environment variables. Set them in the shell before you start the PC app. Nothing needs to be set for the defaults.

| Variable | Default | Purpose |
|---|---|---|
| `HOMEDECK_PORT` | `8910` | TCP port the PC app listens on. Must be 1 to 65535. An invalid value is ignored with a warning in the log, and 8910 is used |
| `HOMEDECK_DATA_DIR` | `%LOCALAPPDATA%\HomeDeck` | Folder for pages, monitor setups and paired phones. Use another folder to experiment without touching your real deck |

For example, to run on port 8912 with a separate data folder:

```powershell
$env:HOMEDECK_PORT = "8912"
$env:HOMEDECK_DATA_DIR = "$env:TEMP\homedeck-test"
dotnet run --project src/HomeDeck.Host/HomeDeck.Host.csproj -c Release
```

If the contents of a file cannot be used, HomeDeck keeps a copy named `<file>.corrupt-<time>` and starts with defaults. The PC app's status line then names the kept copy.

## Troubleshooting

| Symptom | What to check |
|---|---|
| The phone cannot connect | PC app is running; both are on the same network; the network is set to *Private* in Windows; the firewall rule exists |
| The phone keeps showing "Retrying" | The PC app is not running, or the PC has a new address. Start HomeDeck on the PC, or tap **Disconnect**, enter the current address and tap **Connect** |
| Several addresses are listed | Use the one in the same range as the phone's Wi-Fi address |
| "This phone is not paired" | Click **Pair phone** on the PC and enter the new code. This also happens after the app is uninstalled or its data is cleared |
| "The host did not send a pairing challenge" | The PC app is older than the phone app. Update and restart it |
| Server error mentioning the port | Another program, or a second copy of HomeDeck, already uses the port. Change `HOMEDECK_PORT` or stop the other program |
| Guest Wi-Fi does not work | Guest networks usually block devices from reaching each other |
| Android emulator | Use `ws://10.0.2.2:8910/` (or your `HOMEDECK_PORT`), which is the emulator's route to the PC |
