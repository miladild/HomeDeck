using HomeDeck.Shared.Models;
using Microsoft.Extensions.Logging;

namespace HomeDeck.Core.Actions;

public sealed class ActionInvoker : IActionInvoker
{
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
        catch (Exception ex)
        {
            _logger.LogError(ex, "Action {ActionId} threw", invocation.ActionId);
            return ActionResult.Fail(ex.Message);
        }
    }
}
