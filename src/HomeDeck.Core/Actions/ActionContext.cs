namespace HomeDeck.Core.Actions;

/// <summary>
/// Everything an action needs to do its job: the user-supplied parameters
/// and access to host services for cross-cutting concerns (logging, etc.).
/// </summary>
public sealed record ActionContext(
    IReadOnlyDictionary<string, string?> Parameters,
    IServiceProvider Services)
{
    public string? GetParameter(string name) =>
        Parameters.TryGetValue(name, out var value) ? value : null;

    public string GetRequiredParameter(string name) =>
        GetParameter(name) ?? throw new InvalidOperationException($"Missing required action parameter '{name}'.");
}
