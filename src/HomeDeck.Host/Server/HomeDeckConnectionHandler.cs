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
    private readonly IDeckService _deck;
    private readonly HomeDeckServerOptions _options;
    private readonly ILogger<HomeDeckConnectionHandler> _logger;

    public HomeDeckConnectionHandler(
        IDeckService deck,
        IOptions<HomeDeckServerOptions> options,
        ILogger<HomeDeckConnectionHandler> logger)
    {
        _deck = deck;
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
                    var page = await _deck.GetCurrentPageAsync(cancellationToken).ConfigureAwait(false);
                    await connection.SendAsync(
                        new WelcomeMessage(_options.ServerId, _options.ServerName, ProtocolVersion.Current, page.Id),
                        cancellationToken).ConfigureAwait(false);
                    await connection.SendAsync(new PageMessage(PhonePage.From(page)), cancellationToken).ConfigureAwait(false);
                    break;
                }
            case ButtonPressMessage press:
                {
                    // Checked again here: the removal can land between the server's check and this press.
                    if (connection.IsRevoked)
                    {
                        break;
                    }
                    _logger.LogInformation("Client {Id} pressed {Button}", connection.Id, press.ButtonId);
                    // Page updates reach every client through IDeckService.Changed.
                    var result = await _deck.PressAsync(press.ButtonId, cancellationToken).ConfigureAwait(false);
                    if (!result.Success)
                    {
                        await connection.SendAsync(
                            new ErrorMessage("action_failed", result.Message ?? "Action failed."),
                            cancellationToken).ConfigureAwait(false);
                    }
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
