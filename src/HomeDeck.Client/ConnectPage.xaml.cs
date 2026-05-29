using HomeDeck.Client.ViewModels;

namespace HomeDeck.Client;

public partial class ConnectPage : ContentPage
{
    private readonly DeckViewModel _viewModel;

    public ConnectPage(DeckViewModel viewModel)
    {
        _viewModel = viewModel;
        BindingContext = _viewModel;
        InitializeComponent();
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    private async void OnConnectClicked(object? sender, EventArgs e)
    {
        await _viewModel.ConnectAsync();
    }

    private async void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DeckViewModel.IsConnected) && _viewModel.IsConnected)
        {
            // Transition directly to the Mobile Deck view upon successful connection
            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                await Shell.Current.GoToAsync("//MobileDeckPage");
            });
        }
    }

    protected override void OnDisappearing()
    {
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        base.OnDisappearing();
    }
}
