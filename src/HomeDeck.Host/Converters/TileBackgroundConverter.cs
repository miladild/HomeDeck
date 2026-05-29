using System.Globalization;

namespace HomeDeck.Host.Converters;

public sealed class TileBackgroundConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string hex && !string.IsNullOrWhiteSpace(hex))
        {
            try { return Color.FromArgb(hex); }
            catch { }
        }
        return Application.Current?.Resources.TryGetValue("Surface2", out var surface) == true ? surface : Color.FromArgb("#1B1B1F");
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
