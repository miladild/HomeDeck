using HomeDeck.Core.Pages;

namespace HomeDeck.Host.Pages;

public sealed class InMemoryDeckViewState : IDeckViewState
{
    public DeckViewKind Current { get; private set; } = DeckViewKind.Home;

    public void OpenHome() => Current = DeckViewKind.Home;

    public void OpenMonitorSetups() => Current = DeckViewKind.MonitorSetups;
}

