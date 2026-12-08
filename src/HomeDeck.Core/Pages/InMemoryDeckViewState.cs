namespace HomeDeck.Core.Pages;

/// <summary>Which view the deck is showing. Held in memory; the host and phones read it through <see cref="DeckService"/>.</summary>
public sealed class InMemoryDeckViewState : IDeckViewState
{
    private volatile DeckViewKind _current = DeckViewKind.Home;

    public DeckViewKind Current => _current;

    public void OpenHome() => _current = DeckViewKind.Home;

    public void OpenMonitorSetups() => _current = DeckViewKind.MonitorSetups;
}
