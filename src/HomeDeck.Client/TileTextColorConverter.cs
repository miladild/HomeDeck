using System.Globalization;
using HomeDeck.Shared.Models;

namespace HomeDeck.Client;

/// <summary>Text colour for a tile, chosen from its background colour so light tiles stay readable.</summary>
public sealed class TileTextColorConverter : IValueConverter
{
    private static readonly Color LightText = Color.FromArgb("#ECECEF");
    private static readonly Color DarkText = Color.FromArgb("#111111");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => TileContrast.UseDarkText(value as string) ? DarkText : LightText;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
