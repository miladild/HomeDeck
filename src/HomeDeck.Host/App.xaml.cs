using HomeDeck.Host.Devices;
using HomeDeck.Host.Services;
using HomeDeck.Host.ViewModels;

namespace HomeDeck.Host;

public partial class App : Application
{
    private readonly IServiceProvider _services;

    public App(IServiceProvider services)
    {
        _services = services;
        InitializeComponent();
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(new AppShell())
        {
            Title = "HomeDeck",
        };

        var activity = _services.GetRequiredService<WindowActivity>();
        window.Stopped += (_, _) => activity.SetStopped(true);
        window.Resumed += (_, _) => activity.SetStopped(false);
        window.Activated += (_, _) => activity.SetStopped(false);
        window.HandlerChanged += (_, _) => _services.GetRequiredService<DesktopHotkeyBehavior>().Attach(window);

        // Not awaited: blocking the UI thread here could deadlock startup.
        _ = StartAsync();
        return window;
    }

    private async Task StartAsync()
    {
        try
        {
            await HostStartup.StartAsync(_services);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[HomeDeck] startup failed: {ex}");
            System.Diagnostics.Debug.WriteLine($"[HomeDeck] startup failed: {ex}");
            _services.GetRequiredService<ServerStatusViewModel>().ReportStartupFailure(ex.Message);
        }
    }
}
