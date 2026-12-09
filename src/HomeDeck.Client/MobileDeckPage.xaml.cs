using System.ComponentModel;
using System.Diagnostics;
using HomeDeck.Client.ViewModels;
using HomeDeck.Shared.Models;

namespace HomeDeck.Client;

public partial class MobileDeckPage : ContentPage
{
    private readonly DeckViewModel _viewModel;
    private CancellationTokenSource? _bannerCts;

    public MobileDeckPage(DeckViewModel viewModel)
    {
        _viewModel = viewModel;
        BindingContext = _viewModel;
        InitializeComponent();
        SizeChanged += OnPageSizeChanged;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        _viewModel.ErrorShown -= OnErrorShown;
        _viewModel.ErrorShown += OnErrorShown;
        _viewModel.ReturnToConnectRequested -= OnReturnToConnectRequested;
        _viewModel.ReturnToConnectRequested += OnReturnToConnectRequested;
        DeviceDisplay.Current.KeepScreenOn = _viewModel.IsConnected;
        ApplyColumns();
    }

    protected override void OnDisappearing()
    {
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel.ErrorShown -= OnErrorShown;
        _viewModel.ReturnToConnectRequested -= OnReturnToConnectRequested;
        DeviceDisplay.Current.KeepScreenOn = false;
        base.OnDisappearing();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DeckViewModel.IsConnected))
        {
            DeviceDisplay.Current.KeepScreenOn = _viewModel.IsConnected;
        }
        else if (e.PropertyName == nameof(DeckViewModel.DisplayColumns))
        {
            ApplyColumns();
        }
    }

    private void ApplyColumns()
    {
        if (DeckList.ItemsLayout is GridItemsLayout grid)
        {
            grid.Span = _viewModel.DisplayColumns;
        }
    }

    private async void OnDisconnectClicked(object? sender, EventArgs e)
    {
        await _viewModel.DisconnectAsync();
        await Shell.Current.GoToAsync("//ConnectPage");
    }

    private async void OnOpenConnectClicked(object? sender, EventArgs e)
        => await Shell.Current.GoToAsync("//ConnectPage");

    // On a sub-page, system Back does what the on-screen Back tile does. Elsewhere it leaves the app.
    protected override bool OnBackButtonPressed()
    {
        if (_viewModel.FindBackButton() is not { } back) return base.OnBackButtonPressed();

        _ = PressBackAsync(back);
        return true;
    }

    private async Task PressBackAsync(DeckButton back)
    {
        if (!await _viewModel.PressAsync(back))
        {
            await ShowBannerAsync("Not connected");
        }
    }

    private async void OnButtonTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not VisualElement { BindingContext: DeckButton button } tile) return;

        // Send first: no feedback code may delay or block the press.
        var send = _viewModel.PressAsync(button);
        _ = AnimatePressAsync(tile);
        PerformHaptic();

        if (!await send)
        {
            await ShowBannerAsync("Not connected");
        }
    }

    private static async Task AnimatePressAsync(VisualElement tile)
    {
        tile.CancelAnimations();
        // true means a newer press cancelled this animation and now owns the tile.
        if (await tile.ScaleToAsync(0.94, 60)) return;
        await tile.ScaleToAsync(1, 90);
    }

    private static void PerformHaptic()
    {
        try
        {
            if (HapticFeedback.Default.IsSupported)
            {
                HapticFeedback.Default.Perform(HapticFeedbackType.Click);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Haptic feedback failed: {ex.Message}");
        }
    }

    private async void OnErrorShown(object? sender, string message) => await ShowBannerAsync(message);

    private async void OnReturnToConnectRequested(object? sender, EventArgs e)
        => await Shell.Current.GoToAsync("//ConnectPage");

    private async Task ShowBannerAsync(string message)
    {
        _bannerCts?.Cancel();
        var cts = _bannerCts = new CancellationTokenSource();

        ErrorLabel.Text = message;
        ErrorBanner.CancelAnimations();
        ErrorBanner.IsVisible = true;
        await ErrorBanner.FadeToAsync(1, 120);
        try
        {
            await Task.Delay(2500, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return; // a newer message owns the banner
        }

        await ErrorBanner.FadeToAsync(0, 200);
        if (!cts.IsCancellationRequested)
        {
            ErrorBanner.IsVisible = false;
        }
    }

    private void OnPageSizeChanged(object? sender, EventArgs e)
    {
        _viewModel.UpdateViewportWidth(Width);
    }
}
