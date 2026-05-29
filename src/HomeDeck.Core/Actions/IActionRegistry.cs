namespace HomeDeck.Core.Actions;

public interface IActionRegistry
{
    void Register(IAction action);
    IAction? Find(string id);
    IReadOnlyCollection<IAction> All { get; }
}
