namespace HomeDeck.Core.Devices.Display;

public interface IDisplayController
{
    IReadOnlyList<MonitorInfo> ListMonitors();
    void DisableMonitor(string deviceName);
    void EnableMonitor(string deviceName);

    /// <summary>If the monitor is attached, disable it; otherwise enable it. Returns the new state.</summary>
    bool ToggleMonitor(string deviceName);
}
