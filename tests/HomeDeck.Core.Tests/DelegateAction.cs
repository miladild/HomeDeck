using HomeDeck.Core.Actions;

namespace HomeDeck.Core.Tests;

/// <summary>An action whose behaviour the test supplies.</summary>
public sealed class DelegateAction(string id, Func<ActionContext, CancellationToken, Task<ActionResult>> run) : IAction
{
    public string Id { get; } = id;

    public string DisplayName => Id;

    public string? Category => null;

    public Task<ActionResult> ExecuteAsync(ActionContext context, CancellationToken cancellationToken) =>
        run(context, cancellationToken);
}

/// <summary>For tests whose actions capture their dependencies directly rather than resolving them.</summary>
public sealed class NoServices : IServiceProvider
{
    public object? GetService(Type serviceType) => null;
}
