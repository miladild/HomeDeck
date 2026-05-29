namespace HomeDeck.Shared.Models;

/// <summary>
/// The visual + behavioral kind of a deck tile.
/// Determines which DataTemplate is selected and which fields on
/// <see cref="DeckButton"/> are meaningful.
/// </summary>
public enum TileKind
{
    /// <summary>Default: icon + label, fires Action once when tapped.</summary>
    Action = 0,

    /// <summary>Stateful on/off. Color when on; uses IconOff when off.</summary>
    Toggle = 1,

    /// <summary>Opens a sub-page. Shows a mini-grid preview of contents.</summary>
    Folder = 2,

    /// <summary>Live CPU graph — reads from CpuMonitorService.</summary>
    LiveCpu = 3,

    /// <summary>Wide 2x1 now-playing widget — set Span = 2.</summary>
    Media = 4,

    /// <summary>Value control (e.g. master volume). Shows Value % and a bar.</summary>
    Slider = 5,

    /// <summary>Clock readout. Bound to a Clock VM that ticks once a minute.</summary>
    Time = 6,
}
