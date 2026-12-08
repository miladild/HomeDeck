using System.Text.RegularExpressions;
using HomeDeck.Shared.Models;

namespace HomeDeck.Host.Controls;

public partial class TileInspector : ContentView
{
    public static readonly BindableProperty SelectedButtonProperty =
        BindableProperty.Create(nameof(SelectedButton), typeof(DeckButton), typeof(TileInspector), default(DeckButton), BindingMode.TwoWay,
            propertyChanged: (bindable, oldValue, newValue) =>
                ((TileInspector)bindable).OnSelectionChanged((DeckButton?)oldValue, (DeckButton?)newValue));

    public static readonly BindableProperty CanEditProperty =
        BindableProperty.Create(nameof(CanEdit), typeof(bool), typeof(TileInspector), true,
            propertyChanged: (bindable, _, newValue) => ((TileInspector)bindable).ApplyCanEdit((bool)newValue));

    public DeckButton SelectedButton
    {
        get => (DeckButton)GetValue(SelectedButtonProperty);
        set => SetValue(SelectedButtonProperty, value);
    }

    public bool CanEdit
    {
        get => (bool)GetValue(CanEditProperty);
        set => SetValue(CanEditProperty, value);
    }

    public event EventHandler? ConfigureActionRequested;
    public event EventHandler<TileEdit>? Edited;

    public TileInspector() => InitializeComponent();

    private void OnSelectionChanged(DeckButton? old, DeckButton? current)
    {
        var otherTile = old?.Id != current?.Id;
        // Keep text typed for the previous tile before the fields are overwritten.
        if (otherTile && old is not null) CommitText(old);
        if (otherTile) ColorError.IsVisible = false;
        if (otherTile || old?.Title != current?.Title) TitleEntry.Text = current?.Title;
        if (otherTile || old?.Color != current?.Color) ColorEntry.Text = current?.Color;
    }

    private void ApplyCanEdit(bool canEdit)
    {
        Editor.IsEnabled = canEdit;
        ReadOnlyNote.IsVisible = !canEdit;
    }

    private void CommitText(DeckButton button)
    {
        var title = TitleEntry.Text ?? button.Title;
        var color = button.Color;
        var typed = ColorEntry.Text?.Trim();
        if (string.IsNullOrEmpty(typed))
        {
            ColorError.IsVisible = false;
        }
        else if (HexColor().IsMatch(typed))
        {
            color = typed;
            ColorError.IsVisible = false;
        }
        else
        {
            // Only a hex colour is saved: the saved colour stays and the typed text is dropped.
            ColorEntry.Text = button.Color;
            ColorError.Text = "Use #RGB, #RRGGBB or #AARRGGBB. The colour was not changed.";
            ColorError.IsVisible = true;
        }

        if (title != button.Title || color != button.Color)
            Edited?.Invoke(this, new TileEdit(button, button with { Title = title, Color = color }));
    }

    [GeneratedRegex(@"^#(?:[0-9A-Fa-f]{3}|[0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})\z")]
    private static partial Regex HexColor();

    private void OnTextCommitted(object? sender, EventArgs e)
    {
        if (SelectedButton is not null && CanEdit) CommitText(SelectedButton);
    }

    private void SetKind(TileKind kind)
    {
        if (SelectedButton is { } button && CanEdit && button.Kind != kind)
            Edited?.Invoke(this, new TileEdit(button, button with { Kind = kind }));
    }

    private void OnCloseClicked(object? sender, EventArgs e) => SelectedButton = null!;

    private void OnSetKindAction(object? sender, EventArgs e) => SetKind(TileKind.Action);

    private void OnSetKindToggle(object? sender, EventArgs e) => SetKind(TileKind.Toggle);

    private void OnSetKindCpu(object? sender, EventArgs e) => SetKind(TileKind.LiveCpu);

    private void OnConfigureActionClicked(object? sender, EventArgs e)
        => ConfigureActionRequested?.Invoke(this, EventArgs.Empty);
}

public sealed record TileEdit(DeckButton Original, DeckButton Updated);
