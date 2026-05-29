using System.Collections.Concurrent;

namespace HomeDeck.Core.Actions;

public sealed class ActionRegistry : IActionRegistry
{
    private readonly ConcurrentDictionary<string, IAction> _actions = new(StringComparer.Ordinal);

    public void Register(IAction action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (!_actions.TryAdd(action.Id, action))
        {
            throw new InvalidOperationException($"An action with id '{action.Id}' is already registered.");
        }
    }

    public IAction? Find(string id) => _actions.TryGetValue(id, out var action) ? action : null;

    public IReadOnlyCollection<IAction> All => _actions.Values.ToArray();
}
