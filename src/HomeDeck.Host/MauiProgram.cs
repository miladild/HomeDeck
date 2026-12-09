using HomeDeck.Actions.BuiltIn;
using HomeDeck.Core.Actions;
using HomeDeck.Core.Devices.Display;
using HomeDeck.Core.Devices.Input;
using HomeDeck.Core.Pages;
using HomeDeck.Host.Devices;
using HomeDeck.Host.Server;
using HomeDeck.Host.ViewModels;
using HomeDeck.Platform.Windows.Display;
using HomeDeck.Platform.Windows.Input;
using HomeDeck.Server;
using HomeDeck.Server.Pairing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HomeDeck.Host;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        builder.Logging.AddConsole();
#if DEBUG
        builder.Logging.AddDebug();
        builder.Logging.SetMinimumLevel(LogLevel.Debug);
#endif

        ConfigureHomeDeck(builder.Services);
        return builder.Build();
    }

    private static void ConfigureHomeDeck(IServiceCollection services)
    {
        // Platform devices (Windows-only impls behind cross-platform interfaces).
        services.AddSingleton<IDisplayController, DisplayController>();
        services.AddSingleton<IKeyboardSimulator, KeyboardSimulator>();
        services.AddSingleton<DesktopHotkeyBehavior>();
        services.AddSingleton<IDesktopHotkeyBehavior>(sp => sp.GetRequiredService<DesktopHotkeyBehavior>());
        var dataDirectory = ResolveDataDirectory();
        services.AddSingleton(_ => new FileMonitorSetupStore(dataDirectory));
        services.AddSingleton<IMonitorSetupStore>(sp => sp.GetRequiredService<FileMonitorSetupStore>());
        services.AddSingleton<IMonitorAliasStore>(sp => sp.GetRequiredService<FileMonitorSetupStore>());
        services.AddSingleton<IDeckViewState, InMemoryDeckViewState>();

        // Action engine.
        services.AddSingleton<IActionRegistry, ActionRegistry>();
        services.AddSingleton<IActionInvoker, ActionInvoker>();
        services.AddBuiltInActions();

        // Pages.
        services.AddSingleton(sp => new FilePageRepository(dataDirectory, sp.GetRequiredService<ILogger<FilePageRepository>>()));
        services.AddSingleton<IPageRepository>(sp => sp.GetRequiredService<FilePageRepository>());
        services.AddSingleton<IPageNavigationStack>(sp => sp.GetRequiredService<FilePageRepository>());
        services.AddSingleton<IButtonPressHandler, ButtonPressHandler>();
        services.AddSingleton<IDeckService, DeckService>();

        // Server. Pairing decides which phones may connect; the server id it owns is the one advertised.
        services.AddSingleton(_ => new PairingService(dataDirectory));
        services.AddOptions<HomeDeckServerOptions>()
            .Configure<PairingService, ILogger<HomeDeckServer>>((options, pairing, logger) =>
            {
                options.ServerId = pairing.ServerId;
                options.Port = ServerPortSettings.Resolve(
                    Environment.GetEnvironmentVariable(ServerPortSettings.EnvironmentVariable), logger);
            });
        services.AddSingleton<ConnectionManager>();
        services.AddSingleton<IConnectionHandler, HomeDeckConnectionHandler>();
        services.AddSingleton<HomeDeckServer>();

        // App surface.
        services.AddSingleton<ServerStatusViewModel>();
        services.AddTransient<DesktopMainPage>();
        services.AddSingleton<HomeDeck.Host.Services.WindowActivity>();
        services.AddSingleton<HomeDeck.Host.Services.CpuMonitorService>();
        services.AddSingleton<HomeDeck.Host.Services.ClockService>();
    }

    /// <summary>Where pages, monitor setups and paired phones are stored. HOMEDECK_DATA_DIR overrides the default.</summary>
    private static string ResolveDataDirectory()
    {
        var overridden = Environment.GetEnvironmentVariable("HOMEDECK_DATA_DIR");
        return string.IsNullOrWhiteSpace(overridden)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HomeDeck")
            : overridden;
    }
}
