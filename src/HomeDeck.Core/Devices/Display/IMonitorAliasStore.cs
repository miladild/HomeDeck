namespace HomeDeck.Core.Devices.Display;

public interface IMonitorAliasStore
{
    string? GetAlias(string deviceName);
    IReadOnlyDictionary<string, string> GetAllAliases();
    void SetAlias(string deviceName, string? alias);
}

