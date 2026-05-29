using System.Globalization;

namespace HomeDeck.Host.Converters;

public sealed class TileForegroundConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string hex && !string.IsNullOrWhiteSpace(hex))
            return Colors.White;

        return Application.Current?.Resources.TryGetValue("TextPrimary", out var text) == true ? text : Color.FromArgb("#ECECEF");
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
