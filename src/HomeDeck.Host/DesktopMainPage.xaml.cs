using System.Reflection;
using HomeDeck.Host.ViewModels;
using HomeDeck.Shared.Models;
using Microsoft.Maui.ApplicationModel;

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

        VersionLabel.Text = $"HomeDeck Host {GetDisplayVersion()}";

        LeftRail.AddPageRequested += OnAddPageRequested;
        LeftRail.SetupsRequested += OnSetupsRequested;
        TileInspectorPane.Edited += (_, edit) => _ = _viewModel.SaveTileAsync(edit.Original, edit.Updated);
    }

    /// <summary>
    /// The app version stamped at build time from ApplicationDisplayVersion, without any "+metadata" suffix.
    /// </summary>
    private static string GetDisplayVersion()
    {
        var informational = typeof(DesktopMainPage).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (string.IsNullOrWhiteSpace(informational))
            return AppInfo.Current.VersionString;

        var plus = informational.IndexOf('+');
        return plus >= 0 ? informational[..plus] : informational;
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
                await DeckContainer.FadeToAsync(0.95, 150);
            }
            else
            {
                await DeckContainer.FadeToAsync(1, 150);
            }
        }
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _ = _viewModel.RefreshAsync();
    }

    private void OnDeckTileTapped(object? sender, TappedEventArgs e)
    {
        if (sender is VisualElement tile && tile.BindingContext is DeckButton button)
        {
            _ = AnimatePressAsync(tile);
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

    private void OnPairPhoneRequested(object? sender, EventArgs e)
    {
        PairingOverlay.Show(_viewModel);
    }

    private void OnActionPicked(object? sender, HomeDeck.Core.Actions.IAction action)
        => _ = _viewModel.AssignActionAsync(action);

    private static async Task AnimatePressAsync(VisualElement tile)
    {
        tile.CancelAnimations();
        await tile.ScaleToAsync(0.94, 60);
        await tile.ScaleToAsync(1, 90);
    }

    private void OnToggleEditMode(object? sender, EventArgs e)
    {
        _viewModel.Editing = !_viewModel.Editing;
    }
}

