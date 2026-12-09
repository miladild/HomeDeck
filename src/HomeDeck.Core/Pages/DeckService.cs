using HomeDeck.Core.Actions;
using HomeDeck.Core.Devices.Display;
using HomeDeck.Shared.Models;
using Microsoft.Extensions.Logging;

namespace HomeDeck.Core.Pages;

/// <summary>
/// Owns what the deck shows and what a press does, for the host and for phones alike.
/// Presses and navigation run one at a time. <see cref="Changed"/> is raised after that lock is
/// released, so a subscriber may call back into the service. A subscriber must not block waiting on
/// the service, and a subscriber that throws is logged without failing the press.
/// </summary>
/// <remarks>
/// Actions must never call this service: the action lock is held while they run, so that would deadlock.
/// </remarks>
public sealed class DeckService : IDeckService
{
    private readonly IPageRepository _pages;
    private readonly IPageNavigationStack _navigation;
    private readonly IDeckViewState _view;
    private readonly IButtonPressHandler _presses;
    private readonly IDisplayController _displays;
    private readonly IMonitorSetupStore _setups;
    private readonly IMonitorAliasStore _aliases;
    private readonly ILogger<DeckService> _logger;

    // Serializes presses and navigation.
    private readonly SemaphoreSlim _actionGate = new(1, 1);

    // Serializes notifications, so each snapshot is taken after the change it reports and subscribers
    // receive snapshots in the order they were taken.
    private readonly SemaphoreSlim _notifyGate = new(1, 1);

    public DeckService(
        IPageRepository pages,
        IPageNavigationStack navigation,
        IDeckViewState view,
        IButtonPressHandler presses,
        IDisplayController displays,
        IMonitorSetupStore setups,
        IMonitorAliasStore aliases,
        ILogger<DeckService> logger)
    {
        _pages = pages;
        _navigation = navigation;
        _view = view;
        _presses = presses;
        _displays = displays;
        _setups = setups;
        _aliases = aliases;
        _logger = logger;
    }

    public event EventHandler<DeckChangedEventArgs>? Changed;

    public Task<Page> GetCurrentPageAsync(CancellationToken cancellationToken) =>
        BuildCurrentPageAsync(cancellationToken);

    public async Task<ActionResult> PressAsync(string buttonId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(buttonId))
        {
            return ActionResult.Fail("No tile was named.");
        }

        ActionResult result;
        await _actionGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            result = await PressLockedAsync(buttonId, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _actionGate.Release();
        }

        // Also runs for a tile that is no longer on the page: re-announcing the current page
        // brings a phone with a stale grid back in step.
        await RaiseChangedAsync(CancellationToken.None).ConfigureAwait(false);
        return result;
    }

    public async Task<ActionResult> OpenPageAsync(string pageId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(pageId))
        {
            return ActionResult.Fail("No page was named.");
        }

        ActionResult result;
        await _actionGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var target = await _pages.GetAsync(pageId, cancellationToken).ConfigureAwait(false);
            if (target is null)
            {
                result = ActionResult.Fail($"Page not found: {pageId}");
            }
            else
            {
                // Navigating to a page always leaves the generated monitor view.
                _view.OpenHome();
                await _navigation.OpenPageAsync(pageId, cancellationToken).ConfigureAwait(false);
                result = ActionResult.Ok($"Opened {target.Name}");
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // The exception message can hold PC paths, so it is not passed on.
            _logger.LogError(ex, "Could not open page {PageId}", pageId);
            result = ActionResult.Fail($"Could not open page \"{pageId}\". {WhatToCheck(ex)}");
        }
        finally
        {
            _actionGate.Release();
        }

        await RaiseChangedAsync(CancellationToken.None).ConfigureAwait(false);
        return result;
    }

    public Task NotifyChangedAsync(CancellationToken cancellationToken) => RaiseChangedAsync(cancellationToken);

    /// <summary>Runs with the action gate held. Looks the tile up on the page the user is seeing, then runs its actions.</summary>
    private async Task<ActionResult> PressLockedAsync(string buttonId, CancellationToken cancellationToken)
    {
        try
        {
            var page = await BuildCurrentPageAsync(cancellationToken).ConfigureAwait(false);
            var button = page.Buttons.FirstOrDefault(b => string.Equals(b.Id, buttonId, StringComparison.Ordinal));
            if (button is null)
            {
                _logger.LogInformation("Press for tile {ButtonId}, which is not on page {PageId}", buttonId, page.Id);
                return ActionResult.Fail("That tile is no longer on this page.");
            }

            // Off the caller's thread, so a UI thread never runs hardware or shell work.
            return await Task.Run(() => _presses.HandleAsync(button, cancellationToken), cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // The exception message can hold PC paths, so the phone is told the tile and what to check.
            _logger.LogError(ex, "Press for tile {ButtonId} failed", buttonId);
            return ActionResult.Fail($"Tile \"{buttonId}\" failed. {WhatToCheck(ex)}");
        }
    }

    private static string WhatToCheck(Exception ex) =>
        ex is IOException or UnauthorizedAccessException
            ? "Check that pages.json on the PC is not read-only or open in another program."
            : "Check the tile's settings in pages.json on the PC.";

    private async Task<Page> BuildCurrentPageAsync(CancellationToken cancellationToken)
    {
        if (_view.Current != DeckViewKind.MonitorSetups)
        {
            return await _pages.GetActiveAsync(cancellationToken).ConfigureAwait(false);
        }

        // Enumerating monitors is a system call, so it stays off the caller's thread.
        return await Task.Run(
            () => MonitorSetupsPageFactory.Create(_displays.ListMonitors(), _aliases.GetAllAliases(), _setups.GetAll()),
            cancellationToken).ConfigureAwait(false);
    }

    private async Task RaiseChangedAsync(CancellationToken cancellationToken)
    {
        if (Changed is null)
        {
            return;
        }

        await _notifyGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var subscribers = Changed;
            if (subscribers is null)
            {
                return;
            }

            Page page;
            try
            {
                page = await BuildCurrentPageAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Could not read the current page after a change");
                return;
            }

            var args = new DeckChangedEventArgs(page);
            foreach (EventHandler<DeckChangedEventArgs> subscriber in subscribers.GetInvocationList())
            {
                try
                {
                    subscriber(this, args);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "A DeckService.Changed subscriber threw");
                }
            }
        }
        finally
        {
            _notifyGate.Release();
        }
    }
}
