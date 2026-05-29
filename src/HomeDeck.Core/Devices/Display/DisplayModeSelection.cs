namespace HomeDeck.Core.Devices.Display;

/// <summary>
/// Picks a display mode index matching Windows "recommended" behavior when EDID preferred
/// timing isn’t exposed to user-mode code: largest pixel area (native resolution), then
/// highest refresh rate at that resolution.
/// </summary>
public static class DisplayModeSelection
{
    /// <summary>
    /// Returns the index of the best candidate in <paramref name="modes"/>, or -1 if empty.
    /// Tie-break: higher <see cref="ModeCandidate.RefreshHz"/> when area is equal.
    /// </summary>
    public static int SelectBestModeIndex(IReadOnlyList<ModeCandidate> modes)
    {
        ArgumentNullException.ThrowIfNull(modes);
        if (modes.Count == 0) return -1;
        var best = 0;
        for (var i = 1; i < modes.Count; i++)
        {
            var a = (long)modes[i].Width * modes[i].Height;
            var ab = (long)modes[best].Width * modes[best].Height;
            if (a > ab) { best = i; continue; }
            if (a == ab && modes[i].RefreshHz > modes[best].RefreshHz) best = i;
        }
        return best;
    }
}

/// <summary>Width, height, and refresh rate in Hz for a single enumerated mode.</summary>
public readonly record struct ModeCandidate(int Width, int Height, int RefreshHz);
