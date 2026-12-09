using HomeDeck.Core.Actions;
using HomeDeck.Core.Pages;
using HomeDeck.Server;
using HomeDeck.Shared.Protocol;
using Microsoft.Extensions.DependencyInjection;

namespace HomeDeck.Host;

/// <summary>
/// One-time startup wiring: copy every <see cref="IAction"/> registered in DI into the runtime
/// registry, then start the WebSocket server. Called from <see cref="App"/> at startup.
/// </summary>
internal static class HostStartup
{
    private static int _started;

    public static async Task StartAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref _started, 1) == 1)
        {
            return;
        }

        var registry = services.GetRequiredService<IActionRegistry>();
        foreach (var action in services.GetServices<IAction>())
        {
            registry.Register(action);
        }

        var deck = services.GetRequiredService<IDeckService>();
        var connections = services.GetRequiredService<ConnectionManager>();
        deck.Changed += (_, e) => _ = connections.BroadcastAsync(new PageMessage(PhonePage.From(e.Page)), CancellationToken.None);

        var server = services.GetRequiredService<HomeDeckServer>();
        await server.StartAsync(cancellationToken);
    }
}
