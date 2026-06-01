using System.Globalization;

namespace HomeDeck.Host.Converters;

public sealed class IntToProgressConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is int i) return Math.Clamp(i / 100.0, 0.0, 1.0);
        if (value is double d) return Math.Clamp(d, 0.0, 1.0);
        return 0.0;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
