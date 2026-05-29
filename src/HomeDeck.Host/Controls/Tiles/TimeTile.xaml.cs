using HomeDeck.Host.Services;

namespace HomeDeck.Host.Controls.Tiles;

public partial class TimeTile : ContentView
{
    private ClockService? _clock;

    public TimeTile() => InitializeComponent();

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        if (Handler is not null)
        {
            _clock = IPlatformApplication.Current?.Services.GetService<ClockService>();
            if (_clock is not null)
            {
                _clock.PropertyChanged += OnClockChanged;
                Refresh();
            }
        }
        else
        {
            if (_clock is not null) _clock.PropertyChanged -= OnClockChanged;
        }
    }

    private void OnClockChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        => MainThread.BeginInvokeOnMainThread(Refresh);

    private void Refresh()
    {
        if (_clock is null) return;
        TimeLabel.Text = _clock.TimeText;
        DateLabel.Text = _clock.DateText;
    }
}
