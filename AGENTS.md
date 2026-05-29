# HomeDeck Agent Instructions

## Scope
These instructions apply to the entire repository.

## Workflow requirements
- Treat each user request as a **change set**.
- After completing each change set, always:
  1. build relevant projects,
  2. run tests for touched logic where available,
  3. run the app(s) needed to verify the feature path.
- Report verification results clearly (success/failure and key logs).

## Build and run commands
- Host build: `dotnet build src/HomeDeck.Host/HomeDeck.Host.csproj`
- Host run: `dotnet run --project src/HomeDeck.Host/HomeDeck.Host.csproj --no-build`
- Core tests: `dotnet test tests/HomeDeck.Core.Tests/HomeDeck.Core.Tests.csproj`
- Client run (emulator): use Android SDK/adb and launch `com.homedeck.client`.

## Architecture guidance
- Prefer simple host-side file persistence over DB for monitor setup profiles unless explicitly requested otherwise.
- Keep protocol and core models in shared/core projects; keep Windows-specific logic in `HomeDeck.Platform.Windows`.
- Preserve robust monitor safety rules:
  - never disable primary monitor,
  - never disable the last attached monitor.

## UX consistency
- Keep host and mobile deck interactions functionally aligned.
- If actions affect deck state, push/refresh page state so both host and clients stay in sync.

