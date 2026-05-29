namespace HomeDeck.Core.Actions;

/// <summary>
/// Marks a class as an <see cref="IAction"/> for auto-discovery by the registry.
/// Mirrors the metadata we'll later expose to plugin authors.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
public sealed class HomeDeckActionAttribute : Attribute
{
    public string Id { get; }
    public string DisplayName { get; }
    public string? Description { get; init; }
    public string? Category { get; init; }

    public HomeDeckActionAttribute(string id, string displayName)
    {
        Id = id;
        DisplayName = displayName;
    }
}
