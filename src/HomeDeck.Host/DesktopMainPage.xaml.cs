using HomeDeck.Host.ViewModels;
using HomeDeck.Shared.Models;

namespace HomeDeck.Host;

public partial class DesktopMainPage : ContentPage
{
    private readonly ServerStatusViewModel _viewModel;

    public DesktopMainPage(ServerStatusViewModel viewModel)
    {
        _viewModel = viewModel;
        BindingContext = _viewModel;
        InitializeComponent();

        _viewModel.PropertyChanged += OnViewModelPropertyChanged;

        LeftRail.AddPageRequested += OnAddPageRequested;
        LeftRail.SetupsRequested += OnSetupsRequested;
    }

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
    }

    private async void OnAddPageRequested(object? sender, EventArgs e)
    {
        var name = await DisplayPromptAsync("New Page", "Enter a name for the new page:", "Create", "Cancel", "My Page");
        if (!string.IsNullOrWhiteSpace(name))
            await _viewModel.AddSubpageAsync(name);
    }

    private void OnSetupsRequested(object? sender, EventArgs e)
    {
        MonitorSetups.Show(_viewModel);
    }

    private async void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ServerStatusViewModel.Editing))
        {
            if (_viewModel.Editing)
            {
                await DeckContainer.FadeTo(0.95, 150);
            }
            else
            {
                await DeckContainer.FadeTo(1, 150);
            }
        }
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.Refresh();
    }

    private void OnDeckTileTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject bo && bo.BindingContext is DeckButton button)
        {
            if (_viewModel.Editing)
            {
                _viewModel.SelectedButton = button;
            }
            else
            {
                _ = _viewModel.PressAsync(button);
            }
        }
    }

    private void OnConfigureActionRequested(object? sender, EventArgs e)
    {
        ActionPicker.IsVisible = true;
    }

    private void OnActionPicked(object? sender, HomeDeck.Core.Actions.IAction action)
    {
        if (_viewModel.SelectedButton is not null)
        {
            // Update tile action parameters / trigger state mapping here
            _viewModel.SelectedButton = _viewModel.SelectedButton with
            {
                Title = action.DisplayName
            };
        }
    }

    private void OnToggleEditMode(object? sender, EventArgs e)
    {
        _viewModel.Editing = !_viewModel.Editing;
    }
}

