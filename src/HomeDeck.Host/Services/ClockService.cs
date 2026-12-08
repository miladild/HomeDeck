namespace HomeDeck.Host.Services;

public sealed class ClockService(WindowActivity activity) : LiveService(activity)
{
    public string TimeText => DateTime.Now.ToString("HH:mm");
    public string DateText => DateTime.Now.ToString("ddd, MMM d");

    protected override TimeSpan NextDelay()
    {
        var now = DateTime.Now;
        // Just past the next minute boundary.
        return TimeSpan.FromMilliseconds(60_020 - (now.Second * 1000 + now.Millisecond));
    }

    protected override void Tick() => Raise(nameof(TimeText));
}
