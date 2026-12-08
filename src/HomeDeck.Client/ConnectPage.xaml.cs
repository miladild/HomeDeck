using System.ComponentModel;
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
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;

        if (_viewModel.IsConnected)
        {
            // Navigating from inside OnAppearing is unreliable, so queue it.
            Dispatcher.Dispatch(ShowDeck);
            return;
        }

        await _viewModel.TryAutoConnectAsync();
    }

    protected override void OnDisappearing()
    {
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        base.OnDisappearing();
    }

    private async void OnConnectClicked(object? sender, EventArgs e)
    {
        await _viewModel.ConnectAsync();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DeckViewModel.IsConnected) && _viewModel.IsConnected)
        {
            ShowDeck();
        }
    }

    private async void ShowDeck()
    {
        // Unsubscribe first so repeated notifications cannot navigate twice.
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        await Shell.Current.GoToAsync("//MobileDeckPage");
    }
}
