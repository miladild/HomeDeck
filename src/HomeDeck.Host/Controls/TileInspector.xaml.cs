using System.Text.RegularExpressions;
using HomeDeck.Core.Pages;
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

    private const string Nothing = "Nothing";

    // The settings fields on screen, with how to read what each one holds.
    private readonly List<(string Key, Func<string?> Read)> _fields = [];
    private bool _showingActions;

    public event EventHandler<TileEdit>? Edited;
    public event EventHandler<TileMove>? MoveRequested;
    public event EventHandler<DeckButton>? DeleteRequested;

    /// <summary>What exists on this PC for a list field: pages, monitors or setups.</summary>
    public Func<TileFieldKind, IReadOnlyList<FieldOption>>? Options { get; set; }

    public TileInspector()
    {
        InitializeComponent();
        ActionType.ItemsSource = TileActions.All.Select(a => a.Name).Prepend(Nothing).ToList();
    }

    private void OnSelectionChanged(DeckButton? old, DeckButton? current)
    {
        var otherTile = old?.Id != current?.Id;
        // Keep text typed for the previous tile before the fields are overwritten.
        if (otherTile && old is not null) CommitText(old);
        Preview.IsVisible = Editor.IsVisible = current is not null;
        EmptyNote.IsVisible = current is null && CanEdit;
        if (otherTile) ColorError.IsVisible = false;
        if (otherTile || old?.Title != current?.Title) TitleEntry.Text = current?.Title;
        if (otherTile || old?.Color != current?.Color) ColorEntry.Text = current?.Color;
        if (otherTile || old?.Icon != current?.Icon) IconEntry.Text = current?.Icon;
        // Rebuilt only when the stored actions differ, so half-typed settings survive a refresh.
        if (otherTile || !DeckButtonSync.SameActions(old?.OnPress ?? [], current?.OnPress ?? [])) ShowActions(current);
    }

    private void ShowActions(DeckButton? button)
    {
        var actions = button?.OnPress ?? [];
        var first = actions.Count > 0 ? actions[0] : null;
        var type = first is null ? null : TileActions.Find(first.ActionId);

        _showingActions = true;
        ActionType.SelectedIndex = first is null ? 0 : type is null ? -1 : TileActions.All.ToList().IndexOf(type) + 1;
        _showingActions = false;

        ActionError.IsVisible = false;
        ActionNote.Text = actions.Count > 1
            ? $"This button runs {actions.Count} actions. Saving here replaces them with one."
            : first is not null && type is null
                ? $"This button runs {first.ActionId}, which can only be edited in pages.json."
                : null;
        ActionNote.IsVisible = ActionNote.Text is { Length: > 0 };
        BuildFields(type, first?.Parameters);
    }

    private TileActionType? PickedType() =>
        ActionType.SelectedIndex > 0 ? TileActions.All[ActionType.SelectedIndex - 1] : null;

    private void OnActionTypeChanged(object? sender, EventArgs e)
    {
        if (_showingActions) return;
        ActionError.IsVisible = false;
        var type = PickedType();
        var stored = SelectedButton?.OnPress.FirstOrDefault(a => a.ActionId == type?.ActionId);
        BuildFields(type, stored?.Parameters);
    }

    private void BuildFields(TileActionType? type, IReadOnlyDictionary<string, string?>? values)
    {
        ActionFields.Clear();
        _fields.Clear();
        if (type is null) return;

        foreach (var field in type.Fields)
        {
            var value = values?.GetValueOrDefault(field.Key);
            var label = new Label { Text = field.Label };
            label.SetDynamicResource(StyleProperty, "EyebrowLabel");
            ActionFields.Add(label);

            if (field.Kind == TileFieldKind.Text)
            {
                var entry = new Entry { Text = value, Placeholder = field.Placeholder };
                entry.SetDynamicResource(StyleProperty, "HdEntry");
                ActionFields.Add(entry);
                _fields.Add((field.Key, () => entry.Text));
                continue;
            }

            var options = Options?.Invoke(field.Kind).ToList() ?? [];
            // A stored value that no longer exists stays selected, so saving does not silently change it.
            if (!string.IsNullOrEmpty(value) && options.All(o => o.Value != value))
                options.Add(new FieldOption(value, $"{value} (not found)"));

            var picker = new Picker { FontSize = 12 };
            picker.SetDynamicResource(Picker.TextColorProperty, "TextPrimary");
            picker.SetDynamicResource(BackgroundColorProperty, "Surface2");
            picker.ItemsSource = options.Select(o => o.Label).ToList();
            picker.SelectedIndex = options.FindIndex(o => o.Value == value);
            ActionFields.Add(picker);
            _fields.Add((field.Key, () => picker.SelectedIndex >= 0 ? options[picker.SelectedIndex].Value : null));
        }
    }

    private void OnSaveActionClicked(object? sender, EventArgs e)
    {
        if (SelectedButton is not { } button || !CanEdit) return;

        IReadOnlyList<ActionInvocation> actions = [];
        if (PickedType() is { } type)
        {
            var values = _fields.ToDictionary(f => f.Key, f => f.Read());
            if (TileActions.TryCreate(type.ActionId, values, out var error) is not { } invocation)
            {
                ShowActionError(error);
                return;
            }
            actions = [invocation];
        }
        else if (ActionType.SelectedIndex < 0)
        {
            ShowActionError("Choose an action.");
            return;
        }

        ActionError.IsVisible = false;
        Edited?.Invoke(this, new TileEdit(button, button with { OnPress = actions }));
    }

    private void ShowActionError(string? error)
    {
        ActionError.Text = error;
        ActionError.IsVisible = true;
    }

    private void OnMoveEarlierClicked(object? sender, EventArgs e) => Move(-1);

    private void OnMoveLaterClicked(object? sender, EventArgs e) => Move(1);

    private void Move(int offset)
    {
        if (SelectedButton is { } button && CanEdit) MoveRequested?.Invoke(this, new TileMove(button, offset));
    }

    private void OnDeleteClicked(object? sender, EventArgs e)
    {
        if (SelectedButton is { } button && CanEdit) DeleteRequested?.Invoke(this, button);
    }

    private void ApplyCanEdit(bool canEdit)
    {
        Editor.IsEnabled = canEdit;
        ReadOnlyNote.IsVisible = !canEdit;
        EmptyNote.IsVisible = canEdit && SelectedButton is null;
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

        var icon = IconEntry.Text?.Trim();
        if (string.IsNullOrEmpty(icon)) icon = null;
        var iconChanged = (icon ?? string.Empty) != (button.Icon ?? string.Empty);

        if (title != button.Title || color != button.Color || iconChanged)
            Edited?.Invoke(this, new TileEdit(button,
                button with { Title = title, Color = color, Icon = iconChanged ? icon : button.Icon }));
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
}

public sealed record TileEdit(DeckButton Original, DeckButton Updated);

public sealed record TileMove(DeckButton Button, int Offset);

public sealed record FieldOption(string Value, string Label);
