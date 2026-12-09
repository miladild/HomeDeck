using System.Text.Json.Serialization;

namespace HomeDeck.Core.Devices.Display;

public sealed record MonitorSetup(
    string Id,
    string Name,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<MonitorSetupEntry> Entries);

/// <param name="MonitorId">
/// <see cref="MonitorInfo.MonitorId"/> at the time of saving. Setups saved by earlier versions have none.
/// </param>
public sealed record MonitorSetupEntry(
    string DeviceName,
    bool IsEnabled,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? MonitorId = null);

