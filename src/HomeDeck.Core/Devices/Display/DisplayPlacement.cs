namespace HomeDeck.Core.Devices.Display;

/// <summary>The part of the desktop one attached monitor covers, in physical pixels.</summary>
public readonly record struct DesktopArea(int X, int Y, int Width, int Height);

/// <summary>
/// Chooses where to put a monitor that is being turned on and has no remembered position. Windows keeps
/// the primary monitor at (0,0), allows no overlaps or gaps, and asks that an added monitor touch one
/// that is already there.
/// </summary>
public static class DisplayPlacement
{
    /// <summary>
    /// Right of the rightmost attached monitor, level with its top. (0,0) only when none is attached.
    /// </summary>
    public static (int X, int Y) RightOfDesktop(IReadOnlyList<DesktopArea> attached)
    {
        ArgumentNullException.ThrowIfNull(attached);
        if (attached.Count == 0)
        {
            return (0, 0);
        }

        var rightmost = attached
            .OrderByDescending(a => a.X + a.Width)
            .ThenBy(a => Math.Abs((long)a.Y))
            .ThenBy(a => a.Y)
            .First();
        return (rightmost.X + rightmost.Width, rightmost.Y);
    }
}
