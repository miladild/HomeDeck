using HomeDeck.Shared.Models;

namespace HomeDeck.Host.Controls;

public class TileTemplateSelector : DataTemplateSelector
{
    public DataTemplate? ActionTemplate   { get; set; }
    public DataTemplate? ToggleTemplate   { get; set; }
    public DataTemplate? FolderTemplate   { get; set; }
    public DataTemplate? LiveCpuTemplate  { get; set; }
    public DataTemplate? MediaTemplate    { get; set; }
    public DataTemplate? SliderTemplate   { get; set; }
    public DataTemplate? TimeTemplate     { get; set; }

    protected override DataTemplate? OnSelectTemplate(object item, BindableObject container)
    {
        if (item is not DeckButton button) return ActionTemplate;

        return button.Kind switch
        {
            TileKind.Toggle  => ToggleTemplate  ?? ActionTemplate,
            TileKind.Folder  => FolderTemplate  ?? ActionTemplate,
            TileKind.LiveCpu => LiveCpuTemplate ?? ActionTemplate,
            TileKind.Media   => MediaTemplate   ?? ActionTemplate,
            TileKind.Slider  => SliderTemplate  ?? ActionTemplate,
            TileKind.Time    => TimeTemplate    ?? ActionTemplate,
            _                => ActionTemplate,
        };
    }
}
