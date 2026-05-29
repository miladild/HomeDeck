namespace HomeDeck.Shared.Models;

public sealed record Profile(string Id, string Name)
{
    /// <summary>
    /// Returns the uppercase first char of the profile name.
    /// </summary>
    public string Initial => string.IsNullOrEmpty(Name) ? "?" : char.ToUpperInvariant(Name[0]).ToString();
}
