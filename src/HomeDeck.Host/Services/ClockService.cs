using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace HomeDeck.Host.Services;

public sealed class ClockService : INotifyPropertyChanged, IDisposable
{
    private readonly PeriodicTimer _timer = new(TimeSpan.FromSeconds(30));

    public event PropertyChangedEventHandler? PropertyChanged;

    public string TimeText => DateTime.Now.ToString("HH:mm");
    public string DateText => DateTime.Now.ToString("ddd, MMM d");

    public ClockService() => _ = RunAsync();

    private async Task RunAsync()
    {
        while (await _timer.WaitForNextTickAsync().ConfigureAwait(false))
        {
            Raise(nameof(TimeText));
            Raise(nameof(DateText));
        }
    }

    private void Raise([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public void Dispose() => _timer.Dispose();
}
