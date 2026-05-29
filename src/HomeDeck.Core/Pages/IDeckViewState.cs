namespace HomeDeck.Core.Pages;

public enum DeckViewKind
{
    Home = 0,
    MonitorSetups = 1,
}

public interface IDeckViewState
{
    DeckViewKind Current { get; }
    void OpenHome();
    void OpenMonitorSetups();
}

