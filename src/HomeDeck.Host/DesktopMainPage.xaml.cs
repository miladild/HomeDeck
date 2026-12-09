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
        TileInspectorPane.MoveRequested += (_, move) => _ = _viewModel.MoveTileAsync(move.Button, move.Offset);
        TileInspectorPane.DeleteRequested += OnDeleteTileRequested;
        TileInspectorPane.Options = kind => _viewModel.Choices(kind)
            .Select(choice => new Controls.FieldOption(choice.Value, choice.Label))
            .ToArray();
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

    private void OnPairPhoneRequested(object? sender, EventArgs e)
    {
        PairingOverlay.Show(_viewModel);
    }

    private async void OnDeleteTileRequested(object? sender, DeckButton button)
    {
        var name = string.IsNullOrWhiteSpace(button.Title) ? "this button" : $"\"{button.Title}\"";
        if (await DisplayAlertAsync("Delete button", $"Delete {name}?", "Delete", "Cancel"))
            await _viewModel.DeleteTileAsync(button);
    }

    private void OnAddTileClicked(object? sender, EventArgs e) => _ = _viewModel.AddTileAsync();

    private async void OnRenamePageClicked(object? sender, EventArgs e)
    {
        if (_viewModel.ActivePage is not { } page) return;
        var name = await DisplayPromptAsync("Rename page", "New name:", "Rename", "Cancel", initialValue: page.Name);
        // The page can change while the box is open, for example from a phone.
        if (!string.IsNullOrWhiteSpace(name) && _viewModel.ActivePage?.Id == page.Id)
            await _viewModel.RenamePageAsync(name);
    }

    private async void OnDeletePageClicked(object? sender, EventArgs e)
    {
        if (_viewModel.ActivePage is not { } page) return;
        if (await DisplayAlertAsync("Delete page",
                $"Delete the page \"{page.Name}\" with its buttons? Buttons that open it are removed too.",
                "Delete", "Cancel"))
            await _viewModel.DeletePageAsync(page.Id);
    }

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

