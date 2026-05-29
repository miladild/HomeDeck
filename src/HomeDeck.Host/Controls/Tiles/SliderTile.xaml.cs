using System.Globalization;

namespace HomeDeck.Host.Controls.Tiles;

public partial class SliderTile : ContentView
{
    public SliderTile()
    {
        Resources["IntToProgressConverter"] = new IntToProgressConverter();
        InitializeComponent();
    }
}

internal sealed class IntToProgressConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is int i ? i / 100.0 : 0.0;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
