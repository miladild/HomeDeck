# GitHub Copilot Instructions for HomeDeck

## Required completion checklist (every requested change set)
When implementing a requested set of changes, always perform and report:
1. `dotnet build src/HomeDeck.Host/HomeDeck.Host.csproj`
2. `dotnet test tests/HomeDeck.Core.Tests/HomeDeck.Core.Tests.csproj` (if core logic changed)
3. `dotnet run --project src/HomeDeck.Host/HomeDeck.Host.csproj --no-build` for runtime verification

If any step fails, fix the issue before concluding.

## Project conventions
- Use file-based persistence for monitor setup profiles by default (host-owned JSON).
- Keep cross-platform abstractions in `HomeDeck.Core`; platform-specific code in `HomeDeck.Platform.Windows`.
- Keep host and mobile deck functionality behaviorally aligned.
- After actions that change monitor/profile state, regenerate and publish updated page state.

## Safety and reliability
- Never remove guards preventing disable of primary/last attached monitor.
- Prefer explicit, user-friendly error messages over raw platform error codes.

