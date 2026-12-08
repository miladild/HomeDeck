using HomeDeck.Host.Controls.Tiles;
using HomeDeck.Shared.Models;

namespace HomeDeck.Host.Controls;

public partial class DeckTile : ContentView
{
    private TileKind _kind;

    protected override void OnBindingContextChanged()
    {
        base.OnBindingContextChanged();

        if (BindingContext is not DeckButton button)
        {
            Content = null;
            return;
        }

        if (Content is ContentView existing && _kind == button.Kind)
        {
            existing.BindingContext = button;
            return;
        }

        _kind = button.Kind;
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
