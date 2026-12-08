using System.ComponentModel;

namespace HomeDeck.Host.Services;

/// <summary>Tracks whether the main window is stopped (minimized or hidden).</summary>
public sealed class WindowActivity
{
    public bool IsStopped { get; private set; }
    public event EventHandler? Changed;

    public void SetStopped(bool stopped)
    {
        if (IsStopped == stopped) return;
        IsStopped = stopped;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>
/// Runs a timer only while something is subscribed and the window is not stopped.
/// Used from the UI thread only, so ticks resume there too.
/// </summary>
public abstract class LiveService : INotifyPropertyChanged, IDisposable
{
    private readonly WindowActivity _activity;
    private PropertyChangedEventHandler? _handlers;
    private CancellationTokenSource? _cts;

    protected LiveService(WindowActivity activity)
    {
        _activity = activity;
        _activity.Changed += OnActivityChanged;
    }

    public event PropertyChangedEventHandler? PropertyChanged
    {
        add { _handlers += value; Update(); }
        remove { _handlers -= value; Update(); }
    }

    protected abstract TimeSpan NextDelay();
    protected abstract void Tick();

    protected void Raise(string name) => _handlers?.Invoke(this, new PropertyChangedEventArgs(name));

    private void OnActivityChanged(object? sender, EventArgs e) => Update();

    private void Update()
    {
        var shouldRun = _handlers is not null && !_activity.IsStopped;
        if (shouldRun && _cts is null)
        {
            _cts = new CancellationTokenSource();
            _ = RunAsync(_cts.Token);
        }
        else if (!shouldRun)
        {
            Stop();
        }
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            // Yield so the subscriber finishes subscribing before the first tick.
            await Task.Yield();
            while (!cancellationToken.IsCancellationRequested)
            {
                Tick();
                await Task.Delay(NextDelay(), cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Stopped.
        }
    }

    private void Stop()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }

    public void Dispose()
    {
        _activity.Changed -= OnActivityChanged;
        _handlers = null;
        Stop();
    }
}
