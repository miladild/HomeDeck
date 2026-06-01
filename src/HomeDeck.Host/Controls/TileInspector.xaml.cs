using HomeDeck.Shared.Models;

namespace HomeDeck.Host.Controls;

public partial class TileInspector : ContentView
{
    public static readonly BindableProperty SelectedButtonProperty =
        BindableProperty.Create(nameof(SelectedButton), typeof(DeckButton), typeof(TileInspector), default(DeckButton), BindingMode.TwoWay);

    public DeckButton SelectedButton
    {
        get => (DeckButton)GetValue(SelectedButtonProperty);
        set => SetValue(SelectedButtonProperty, value);
    }

    public event EventHandler? ConfigureActionRequested;

    public TileInspector() => InitializeComponent();

    private void OnCloseClicked(object? sender, EventArgs e) => SelectedButton = null!;

    private void OnSetKindAction(object? sender, EventArgs e)
    {
        if (SelectedButton is not null) SelectedButton = SelectedButton with { Kind = TileKind.Action };
    }

    private void OnSetKindToggle(object? sender, EventArgs e)
    {
        if (SelectedButton is not null) SelectedButton = SelectedButton with { Kind = TileKind.Toggle };
    }

    private void OnSetKindCpu(object? sender, EventArgs e)
    {
        if (SelectedButton is not null) SelectedButton = SelectedButton with { Kind = TileKind.LiveCpu };
    }

    private void OnConfigureActionClicked(object? sender, EventArgs e)
    {
        ConfigureActionRequested?.Invoke(this, EventArgs.Empty);
    }
}
