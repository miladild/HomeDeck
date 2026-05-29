using System.Globalization;

namespace HomeDeck.Host.Controls.Tiles;

public partial class ToggleTile : ContentView
{
    public ToggleTile()
    {
        Resources["BoolToStateLabel"] = new BoolToStateLabelConverter();
        InitializeComponent();
    }
}

internal sealed class BoolToStateLabelConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is true ? "ON" : "OFF";

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
