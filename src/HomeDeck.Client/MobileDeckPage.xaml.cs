using HomeDeck.Client.ViewModels;
using HomeDeck.Shared.Models;

namespace HomeDeck.Client;

public partial class MobileDeckPage : ContentPage
{
    private readonly DeckViewModel _viewModel;

    public MobileDeckPage(DeckViewModel viewModel)
    {
        _viewModel = viewModel;
        BindingContext = _viewModel;
        InitializeComponent();
        SizeChanged += OnPageSizeChanged;
    }

    private async void OnDisconnectClicked(object? sender, EventArgs e)
    {
        await _viewModel.DisconnectAsync();
        await Shell.Current.GoToAsync("//ConnectPage");
    }

    private async void OnButtonTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject element && element.BindingContext is DeckButton button)
        {
            try
            {
                HapticFeedback.Default.Perform(HapticFeedbackType.Click);
                await _viewModel.PressAsync(button);
            }
            catch
            {
                // handle dropped connection in UI cleanly
            }
        }
    }

    private void OnPageSizeChanged(object? sender, EventArgs e)
    {
        _viewModel.UpdateViewportWidth(Width);
    }
}
