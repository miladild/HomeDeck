namespace HomeDeck.Core.Devices.Display;

public sealed record MonitorSetup(
    string Id,
    string Name,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<MonitorSetupEntry> Entries);

public sealed record MonitorSetupEntry(
    string DeviceName,
    bool IsEnabled);

