using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace HomeDeck.Host.Services;

public sealed class CpuMonitorService : INotifyPropertyChanged, IDisposable
{
    private readonly PeriodicTimer _timer = new(TimeSpan.FromSeconds(1));
    private readonly Random _rng = new();
    private readonly List<float> _samples = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    public IReadOnlyList<float> Samples => _samples;
    public float Current { get; private set; }

    public CpuMonitorService() => _ = RunAsync();

    private async Task RunAsync()
    {
        while (await _timer.WaitForNextTickAsync().ConfigureAwait(false))
        {
            Current = (float)(_rng.NextDouble() * 60 + 10);
            _samples.Add(Current);
            if (_samples.Count > 30) _samples.RemoveAt(0);
            Raise(nameof(Samples));
            Raise(nameof(Current));
        }
    }

    private void Raise([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public void Dispose() => _timer.Dispose();
}
