using System.Globalization;

namespace HomeDeck.Shared.Models;

/// <summary>
/// Picks a readable text colour for a tile background. Uses WCAG relative luminance and contrast ratio.
/// </summary>
public static class TileContrast
{
    // Near-black text used as the dark option, so the choice is between white and near-black.
    private const double DarkTextLuminance = 0.0056; // #111111

    /// <summary>
    /// True when near-black text has a higher contrast ratio than white on <paramref name="hexColor"/>.
    /// Accepts #RGB, #RRGGBB and #AARRGGBB (alpha is ignored). Returns false for null or unparsable values.
    /// </summary>
    public static bool UseDarkText(string? hexColor)
    {
        if (!TryParseRgb(hexColor, out var r, out var g, out var b))
        {
            return false;
        }

        var luminance = RelativeLuminance(r, g, b);
        var contrastWithWhite = 1.05 / (luminance + 0.05);
        var contrastWithDark = (luminance + 0.05) / (DarkTextLuminance + 0.05);
        return contrastWithDark > contrastWithWhite;
    }

    private static bool TryParseRgb(string? hexColor, out byte r, out byte g, out byte b)
    {
        r = g = b = 0;
        if (string.IsNullOrWhiteSpace(hexColor))
        {
            return false;
        }

        var hex = hexColor.Trim();
        if (hex.StartsWith('#'))
        {
            hex = hex[1..];
        }

        if (hex.Length == 3)
        {
            hex = $"{hex[0]}{hex[0]}{hex[1]}{hex[1]}{hex[2]}{hex[2]}";
        }
        else if (hex.Length == 8)
        {
            hex = hex[2..];
        }
        else if (hex.Length != 6)
        {
            return false;
        }

        if (!hex.All(Uri.IsHexDigit))
        {
            return false;
        }

        r = byte.Parse(hex.AsSpan(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        g = byte.Parse(hex.AsSpan(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        b = byte.Parse(hex.AsSpan(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return true;
    }

    private static double RelativeLuminance(byte r, byte g, byte b) =>
        0.2126 * Linear(r) + 0.7152 * Linear(g) + 0.0722 * Linear(b);

    private static double Linear(byte channel)
    {
        var c = channel / 255.0;
        return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }
}
