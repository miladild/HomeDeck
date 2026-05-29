namespace HomeDeck.Host.Controls.Tiles;

public partial class ActionTile : ContentView
{
    public ActionTile() => InitializeComponent();

    private void OnPointerEntered(object? sender, PointerEventArgs e) => VisualStateManager.GoToState(this, "PointerOver");
    private void OnPointerExited(object? sender, PointerEventArgs e) => VisualStateManager.GoToState(this, "Normal");
}
