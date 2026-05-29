using HomeDeck.Core.Actions;

namespace HomeDeck.Host.Controls;

public partial class ActionPickerModal : ContentView
{
    private IActionRegistry? _actionRegistry;
    private List<IAction> _allActions = new();

    public event EventHandler<IAction>? ActionPicked;

    public ActionPickerModal()
    {
        InitializeComponent();
    }

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        if (Handler is not null)
        {
            _actionRegistry = IPlatformApplication.Current?.Services.GetService<IActionRegistry>();
            LoadActions();
        }
    }

    private void LoadActions()
    {
        if (_actionRegistry is null) return;
        _allActions = _actionRegistry.All.ToList();
        ActionsList.ItemsSource = _allActions;
    }

    private void OnSearchTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(e.NewTextValue))
        {
            ActionsList.ItemsSource = _allActions;
        }
        else
        {
            var filter = e.NewTextValue.ToLowerInvariant();
            ActionsList.ItemsSource = _allActions
                .Where(a => a.DisplayName.ToLowerInvariant().Contains(filter) || a.Id.ToLowerInvariant().Contains(filter))
                .ToList();
        }
    }

    private void OnActionSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is IAction action)
        {
            ActionsList.SelectedItem = null;
            IsVisible = false;
            ActionPicked?.Invoke(this, action);
        }
    }

    private void OnCancelClicked(object? sender, EventArgs e)
    {
        IsVisible = false;
    }
}
