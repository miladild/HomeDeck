using HomeDeck.Core.Pages;
using HomeDeck.Server;
using HomeDeck.Shared.Protocol;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HomeDeck.Host.Server;

/// <summary>
/// Bridges incoming WebSocket messages to the action engine. Stateless on purpose;
/// per-connection state (current page, etc.) can be added when we support multi-page nav.
/// </summary>
public sealed class HomeDeckConnectionHandler : IConnectionHandler
{
    private readonly IPageRepository _pages;
    private readonly IButtonPressHandler _press;
    private readonly ConnectionManager _connections;
    private readonly HomeDeckServerOptions _options;
    private readonly ILogger<HomeDeckConnectionHandler> _logger;

    public HomeDeckConnectionHandler(
        IPageRepository pages,
        IButtonPressHandler press,
        ConnectionManager connections,
        IOptions<HomeDeckServerOptions> options,
        ILogger<HomeDeckConnectionHandler> logger)
    {
        _pages = pages;
        _press = press;
        _connections = connections;
        _options = options.Value;
        _logger = logger;
    }

    public Task OnConnectedAsync(HomeDeckConnection connection, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Client {Id} connected", connection.Id);
        return Task.CompletedTask;
    }

    public async Task OnMessageAsync(HomeDeckConnection connection, HomeDeckMessage message, CancellationToken cancellationToken)
    {
        switch (message)
        {
            case HelloMessage hello:
                {
                    _logger.LogInformation("Client {Id} hello: {Name} (proto {Version})",
                        connection.Id, hello.ClientName, hello.ProtocolVersion);
                    var page = await _pages.GetActiveAsync(cancellationToken).ConfigureAwait(false);
                    await connection.SendAsync(
                        new WelcomeMessage(_options.ServerId, _options.ServerName, ProtocolVersion.Current, page.Id),
                        cancellationToken).ConfigureAwait(false);
                    await connection.SendAsync(new PageMessage(page), cancellationToken).ConfigureAwait(false);
                    break;
                }
            case ButtonPressMessage press:
                {
                    var page = await _pages.GetActiveAsync(cancellationToken).ConfigureAwait(false);
                    _logger.LogInformation("Client {Id} pressed {Button}", connection.Id, press.ButtonId);
                    await _press.HandleAsync(page.Id, press.ButtonId, cancellationToken).ConfigureAwait(false);

                    var refreshed = await _pages.GetActiveAsync(cancellationToken).ConfigureAwait(false);
                    await _connections.BroadcastAsync(new PageMessage(refreshed), cancellationToken).ConfigureAwait(false);
                    break;
                }
            default:
                _logger.LogDebug("Client {Id}: unhandled message {Type}", connection.Id, message.GetType().Name);
                break;
        }
    }

    public Task OnDisconnectedAsync(HomeDeckConnection connection, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Client {Id} disconnected", connection.Id);
        return Task.CompletedTask;
    }
}
