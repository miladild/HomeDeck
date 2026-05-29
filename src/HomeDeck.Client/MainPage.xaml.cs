using HomeDeck.Client.ViewModels;
using HomeDeck.Shared.Models;

namespace HomeDeck.Client;

public partial class MainPage : ContentPage
{
    private readonly DeckViewModel _viewModel;

    public MainPage(DeckViewModel viewModel)
    {
        _viewModel = viewModel;
        BindingContext = _viewModel;
        InitializeComponent();
        SizeChanged += OnPageSizeChanged;
    }

    private async void OnConnectClicked(object? sender, EventArgs e)
    {
        await _viewModel.ConnectAsync();
    }

    private async void OnDisconnectClicked(object? sender, EventArgs e)
    {
        await _viewModel.DisconnectAsync();
    }

    private async void OnButtonTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject element && element.BindingContext is DeckButton button)
        {
            try
            {
                await _viewModel.PressAsync(button);
            }
            catch
            {
                // surface in UI later; for now just swallow so a dropped connection doesn't crash
            }
        }
    }

    private void OnPageSizeChanged(object? sender, EventArgs e)
    {
        _viewModel.UpdateViewportWidth(Width);
    }
}
