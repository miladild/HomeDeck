using HomeDeck.Shared.Models;
using Microsoft.Extensions.Logging;

namespace HomeDeck.Core.Actions;

public sealed class ActionInvoker : IActionInvoker
{
    private const string HotkeyActionId = "homedeck.keyboard.hotkey";

    private readonly IActionRegistry _registry;
    private readonly IServiceProvider _services;
    private readonly ILogger<ActionInvoker> _logger;

    public ActionInvoker(IActionRegistry registry, IServiceProvider services, ILogger<ActionInvoker> logger)
    {
        _registry = registry;
        _services = services;
        _logger = logger;
    }

    public async Task<ActionResult> InvokeAsync(ActionInvocation invocation, CancellationToken cancellationToken)
    {
        var action = _registry.Find(invocation.ActionId);
        if (action is null)
        {
            _logger.LogWarning("No action registered for id {ActionId}", invocation.ActionId);
            return ActionResult.Fail($"Unknown action: {invocation.ActionId}");
        }

        try
        {
            var context = new ActionContext(invocation.Parameters, _services);
            return await action.ExecuteAsync(context, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (InvalidOperationException ex)
        {
            // Business-logic refusals (e.g. "monitor not found", "primary refused").
            // No stack trace — the message is the useful bit.
            _logger.LogWarning("Action {ActionId} refused: {Reason}", invocation.ActionId, ex.Message);
            return ActionResult.Fail(ex.Message);
        }
        catch (Exception ex) when (invocation.ActionId == HotkeyActionId && ex is FormatException or ArgumentException)
        {
            // The hotkey parser's messages only quote the tile's own hotkey, and say which part is wrong.
            _logger.LogWarning("Action {ActionId} refused: {Reason}", invocation.ActionId, ex.Message);
            return ActionResult.Fail(ex.Message);
        }
        catch (Exception ex)
        {
            // Any other message can hold PC paths or user names, so the phone is only told what to check.
            _logger.LogError(ex, "Action {ActionId} threw", invocation.ActionId);
            return ActionResult.Fail($"Action \"{invocation.ActionId}\" could not run. {WhatToCheck(invocation.ActionId, ex)}");
        }
    }

    private static string WhatToCheck(string actionId, Exception ex)
    {
        // Monitor tiles are generated, so there are no settings of theirs to look at.
        if (actionId.StartsWith("homedeck.display.", StringComparison.Ordinal))
        {
            return "Check the monitors on the PC and try again.";
        }

        if (actionId.StartsWith("homedeck.page.", StringComparison.Ordinal)
            && ex is IOException or UnauthorizedAccessException)
        {
            return "Check that pages.json on the PC is not read-only or open in another program.";
        }

        return "Check this tile's settings in pages.json on the PC.";
    }
}
