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
| `scripts/dev-clean-restart.ps1` | Stops whatever holds port 8910, starts an emulator if needed, then does the same |

Both need `adb` on `PATH`, and the second also needs `emulator`. Pass `-AdbTarget` or `-AvdName` to choose a device.

## Adding an action

1. Add a class in `src/HomeDeck.Actions.BuiltIn` that implements `IAction` and has a `[HomeDeckAction]` attribute.
2. Register it in `BuiltInActionsRegistration.cs`.
3. Put anything Windows-specific behind an interface in `HomeDeck.Core` and implement it in `HomeDeck.Platform.Windows`.
4. Add tests for the logic in `HomeDeck.Core.Tests`.

## Rules that must stay true

- Never turn off the primary monitor or the last active monitor.
- A socket that is not paired gets nothing and can do nothing.
- Anything that changes deck state goes through `DeckService`, so the PC and phones stay in step.
