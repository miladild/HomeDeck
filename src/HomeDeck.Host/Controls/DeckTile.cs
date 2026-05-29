using HomeDeck.Host.Controls.Tiles;
using HomeDeck.Shared.Models;

namespace HomeDeck.Host.Controls;

public partial class DeckTile : ContentView
{
    public static readonly BindableProperty SelectedButtonProperty =
        BindableProperty.Create(nameof(SelectedButton), typeof(DeckButton), typeof(DeckTile), default(DeckButton), BindingMode.TwoWay);

    public DeckButton SelectedButton
    {
        get => (DeckButton)GetValue(SelectedButtonProperty);
        set => SetValue(SelectedButtonProperty, value);
    }

    protected override void OnBindingContextChanged()
    {
        base.OnBindingContextChanged();

        if (BindingContext is not DeckButton button)
        {
            Content = null;
            return;
        }

        ContentView tile = button.Kind switch
        {
            TileKind.Toggle  => new ToggleTile(),
            TileKind.Folder  => new FolderTile(),
            TileKind.LiveCpu => new LiveCpuTile(),
            TileKind.Media   => new MediaTile(),
            TileKind.Slider  => new SliderTile(),
            TileKind.Time    => new TimeTile(),
            _                => new ActionTile(),
        };

        tile.BindingContext = button;
        Content = tile;
    }
}
