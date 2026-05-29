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
        // Start the server before the first window appears so the UI can immediately
        // reflect listening state and so the very first client connection works.
        try
        {
            HostStartup.StartAsync(_services).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[HomeDeck] startup failed: {ex}");
            System.Diagnostics.Debug.WriteLine($"[HomeDeck] startup failed: {ex}");
        }

        return new Window(new AppShell())
        {
            Title = "HomeDeck",
        };
    }
}
