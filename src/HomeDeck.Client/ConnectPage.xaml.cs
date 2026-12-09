using System.ComponentModel;
using HomeDeck.Client.ViewModels;

namespace HomeDeck.Client;

public partial class ConnectPage : ContentPage
{
    private readonly DeckViewModel _viewModel;

    // Set when the user opened this page while connected, so it does not send them straight back.
    private bool _stayHere;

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

        // Shell builds a new page for every visit, so only the window knows whether this is its first.
        var startup = Shell.Current is AppShell shell && shell.TakeStartup();
        _stayHere = !startup && _viewModel.IsConnected;

        if (_viewModel.IsConnected)
        {
            // A new window over a live connection starts on the deck.
            // Navigating from inside OnAppearing is unreliable, so queue it.
            if (startup) Dispatcher.Dispatch(ShowDeck);
            return;
        }

        await _viewModel.TryAutoConnectAsync();
    }

    protected override void OnDisappearing()
    {
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        base.OnDisappearing();
    }

    private async void OnConnectClicked(object? sender, EventArgs e) => await ConnectAsync();

    private async void OnEntryCompleted(object? sender, EventArgs e) => await ConnectAsync();

    private async Task ConnectAsync()
    {
        await HideKeyboardAsync(UrlEntry);
        await HideKeyboardAsync(CodeEntry);

        var stayed = _stayHere;
        var connected = await _viewModel.ConnectAsync();
        if (!_viewModel.IsConnected)
        {
            _stayHere = false;
        }
        else if (connected && stayed)
        {
            // Otherwise the property handler has already navigated.
            ShowDeck();
        }
    }

    private static async Task HideKeyboardAsync(Entry entry)
    {
        if (entry.IsSoftInputShowing())
        {
            await entry.HideSoftInputAsync(CancellationToken.None);
        }
    }

    // The keyboard shrinks the page; bring Connect back into view while the code is being typed.
    private async void OnFormSizeChanged(object? sender, EventArgs e) => await RevealConnectAsync();

    private async void OnCodeFocused(object? sender, FocusEventArgs e) => await RevealConnectAsync();

    private async Task RevealConnectAsync()
    {
        if (!CodeEntry.IsFocused) return;

        // Let the resized layout settle before asking where the button is.
        await Task.Delay(100);
        await FormScroll.ScrollToAsync(ConnectButton, ScrollToPosition.MakeVisible, animated: false);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // CanConnect is false while an attempt the user started is still replacing the session.
        if (e.PropertyName == nameof(DeckViewModel.IsConnected)
            && _viewModel.IsConnected && _viewModel.CanConnect && !_stayHere)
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
