namespace HomeDeck.Core.Devices.Display;

public interface IMonitorSetupStore
{
    IReadOnlyList<MonitorSetup> GetAll();
    MonitorSetup SaveCurrent(string? name, IReadOnlyList<MonitorInfo> monitors);
    MonitorSetup? GetById(string id);
    bool Rename(string id, string newName);
    bool Delete(string id);
}

