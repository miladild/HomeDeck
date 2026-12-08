# Development

See [setup](setup.md) for the tools you need.

## Build and test

```powershell
dotnet build HomeDeck.slnx
dotnet test HomeDeck.slnx
```

- `tests/HomeDeck.Core.Tests`: deck logic, persistence, monitor setups, hotkey parsing, the example deck.
- `tests/HomeDeck.Networking.Tests`: server, client connection and pairing over real local sockets.

The tests never change monitors, send keys or touch your data folder.

## Run

```powershell
dotnet run --project src/HomeDeck.Host/HomeDeck.Host.csproj
```

To keep your real deck out of the way:

```powershell
$env:HOMEDECK_DATA_DIR = "$env:TEMP\homedeck-dev"
```

A running host acts on the real PC. Monitor, lock and desktop tiles do what they say while you test.

## Scripts

| Script | Does |
|---|---|
| `scripts/dev-loop.ps1` | Tests, builds and starts the host, then builds, installs and launches the phone app on a running emulator |
| `scripts/dev-clean-restart.ps1` | Stops whatever holds the HomeDeck port, starts an emulator if needed, then does the same |

Both scripts take their settings from parameters or environment variables. A parameter wins over the variable, and the variable wins over the default.

| Parameter | Variable | Default | Purpose |
|---|---|---|---|
| `-AdbTarget` | `HOMEDECK_ADB_TARGET` | `emulator-5554` | Device that adb installs to and launches the phone app on |
| `-AvdName` | `HOMEDECK_AVD` | First AVD listed by `emulator -list-avds` | Emulator to start (`dev-clean-restart.ps1` only) |
| `-Port` | `HOMEDECK_PORT` | `8910` | Host port the scripts free and check, and the port the host starts on |

The scripts find `adb` and `emulator` on `PATH` first. If they are not there, they look in `ANDROID_HOME`, then `ANDROID_SDK_ROOT`. If neither works, the script stops with an error that says what to set. `emulator` is only looked up by `dev-clean-restart.ps1`, and only when it has to start an emulator. `adb` is not needed for `dev-loop.ps1 -NoClientLaunch`.

```powershell
$env:HOMEDECK_ADB_TARGET = "emulator-5556"
$env:HOMEDECK_AVD = "Pixel_7_API_35"
.\scripts\dev-clean-restart.ps1 -Port 8912
```

If the app closes right after launch, an earlier install has probably left stale files on the device. Run `adb uninstall com.homedeck.client` and run the script again. The phone then needs pairing again.

## Adding an action

1. Add a class in `src/HomeDeck.Actions.BuiltIn` that implements `IAction` and has a `[HomeDeckAction]` attribute.
2. Register it in `BuiltInActionsRegistration.cs`.
3. Put anything Windows-specific behind an interface in `HomeDeck.Core` and implement it in `HomeDeck.Platform.Windows`.
4. Add tests for the logic in `HomeDeck.Core.Tests`.

## Rules that must stay true

- Never turn off the primary monitor or the last active monitor.
- A socket that is not paired gets nothing and can do nothing.
- Anything that changes deck state goes through `DeckService`, so the PC and phones stay in step.
