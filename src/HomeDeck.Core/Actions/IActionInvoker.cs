using HomeDeck.Shared.Models;

namespace HomeDeck.Core.Actions;

public interface IActionInvoker
{
    Task<ActionResult> InvokeAsync(ActionInvocation invocation, CancellationToken cancellationToken);
}
