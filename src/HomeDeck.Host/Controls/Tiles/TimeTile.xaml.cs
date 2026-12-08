using HomeDeck.Host.Services;

namespace HomeDeck.Host.Controls.Tiles;

public partial class TimeTile : ContentView
{
    private ClockService? _clock;

    public TimeTile()
    {
        InitializeComponent();
        Loaded += (_, _) => Subscribe();
        Unloaded += (_, _) => Unsubscribe();
    }

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        if (Handler is null) Unsubscribe();
        else Subscribe();
    }

    private void Subscribe()
    {
        _clock ??= IPlatformApplication.Current?.Services.GetService<ClockService>();
        if (_clock is null) return;
        _clock.PropertyChanged -= OnClockChanged;
        _clock.PropertyChanged += OnClockChanged;
        Refresh();
    }

    private void Unsubscribe()
    {
        if (_clock is not null) _clock.PropertyChanged -= OnClockChanged;
    }

    private void OnClockChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        => Refresh();

    private void Refresh()
    {
        if (_clock is null) return;
        TimeLabel.Text = _clock.TimeText;
        DateLabel.Text = _clock.DateText;
    }
}
