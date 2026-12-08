using HomeDeck.Platform.Windows.Diagnostics;

namespace HomeDeck.Host.Services;

public sealed class CpuMonitorService(WindowActivity activity) : LiveService(activity)
{
    private readonly CpuSampler _sampler = new();
    private readonly List<float> _samples = new();

    public IReadOnlyList<float> Samples => _samples;
    public float Current { get; private set; }

    protected override TimeSpan NextDelay() => TimeSpan.FromSeconds(1);

    protected override void Tick()
    {
        if (_sampler.Sample() is not { } load) return;
        Current = load;
        _samples.Add(load);
        if (_samples.Count > 30) _samples.RemoveAt(0);
        Raise(nameof(Current));
    }
}
