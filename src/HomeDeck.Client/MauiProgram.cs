using HomeDeck.Core.Client;
using HomeDeck.Client.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HomeDeck.Client;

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

#if DEBUG
        builder.Logging.AddDebug();
#endif

        builder.Services.AddSingleton<IPairingStore, SecurePairingStore>();
        builder.Services.AddSingleton<IHomeDeckClientConnection, HomeDeckClientConnection>();
        builder.Services.AddSingleton<DeckViewModel>();
        builder.Services.AddTransient<ConnectPage>();
        builder.Services.AddTransient<MobileDeckPage>();

        return builder.Build();
    }
}
