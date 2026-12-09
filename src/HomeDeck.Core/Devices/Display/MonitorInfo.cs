namespace HomeDeck.Core.Devices.Display;

/// <summary>
/// Snapshot of a display source on the host. Mirrors what Settings → Display shows:
/// a 1-based <see cref="WindowsIndex"/>, a friendly EDID-derived <see cref="FriendlyName"/>,
/// and a <see cref="ConnectorKind"/> like "HDMI" or "USB" when known.
/// </summary>
public sealed record MonitorInfo(
    string DeviceName,
    string FriendlyName,
    bool IsAttached,
    bool IsPrimary,
    int Width,
    int Height,
    int WindowsIndex,
    string? ConnectorKind)
{
    /// <summary>
    /// Identifies the monitor on its output, whatever source name it has and across restarts. Null when
    /// Windows reports none.
    /// </summary>
    public string? MonitorId { get; init; }

    /// <summary>
    /// Source names that also stand for this monitor and are not listed. Saved setups and aliases may use them.
    /// </summary>
    public IReadOnlyList<string> OtherNames { get; init; } = [];
}
