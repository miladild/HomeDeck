using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using HomeDeck.Core.Client;
using HomeDeck.Core.Pages;
using HomeDeck.Shared.Models;
using HomeDeck.Shared.Protocol;
using DeckPage = HomeDeck.Shared.Models.Page;

namespace HomeDeck.Client.ViewModels;

/// <summary>Shared state of both pages. Every state change is made on the main thread.</summary>
public sealed class DeckViewModel : INotifyPropertyChanged
{
    private const string UrlKey = "host_url";
    private const string AutoConnectKey = "auto_connect";

    private static readonly Brush ConnectedBrush = new SolidColorBrush(Microsoft.Maui.Graphics.Color.FromArgb("#6CCF8E"));
    private static readonly Brush PendingBrush = new SolidColorBrush(Microsoft.Maui.Graphics.Color.FromArgb("#E5B567"));
    private static readonly Brush OfflineBrush = new SolidColorBrush(Microsoft.Maui.Graphics.Color.FromArgb("#E06C75"));

    private readonly IHomeDeckClientConnection _connection;
    private bool _autoConnectTried;
    private bool _isConnecting;
    private string? _connectError;
    private bool _needsPairing;
    private string _pairingCode = string.Empty;
    private int _columns = 4;
    private double _viewportWidth;

    // 10.0.2.2 is the Android emulator's loopback to the host PC. Only an emulator can reach it,
    // so a real phone starts empty and the user types the PC's LAN address shown on the host.
    private static string DefaultServerUrl =>
        DeviceInfo.Current.DeviceType == DeviceType.Virtual ? "ws://10.0.2.2:8910/" : string.Empty;

    private string _serverUrl = Preferences.Default.Get(UrlKey, DefaultServerUrl);

    public DeckViewModel(IHomeDeckClientConnection connection)
    {
        _connection = connection;
        _connection.StateChanged += OnStateChanged;
        _connection.PageReceived += OnPageReceived;
        _connection.ErrorReceived += OnErrorReceived;
        _connection.PairingRejected += OnPairingRejected;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>A message from the host that should be shown briefly. Raised on the main thread.</summary>
    public event EventHandler<string>? ErrorShown;

    /// <summary>The host refused this phone while the deck was open. Raised on the main thread; the page goes back to Connect.</summary>
    public event EventHandler? ReturnToConnectRequested;

    public ObservableCollection<DeckButton> Buttons { get; } = new();

    public string ServerUrl
    {
        get => _serverUrl;
        set { if (_serverUrl != value) { _serverUrl = value; Raise(); } }
    }

    /// <summary>True after the host refused this phone. The pairing code field is shown only then.</summary>
    public bool NeedsPairing
    {
        get => _needsPairing;
        private set { if (_needsPairing != value) { _needsPairing = value; Raise(); } }
    }

    /// <summary>The six-digit code from the host's Pair phone window. Sent once, then cleared.</summary>
    public string PairingCode
    {
        get => _pairingCode;
        set { if (_pairingCode != value) { _pairingCode = value; Raise(); } }
    }

    public bool IsConnected => _connection.State == ConnectionState.Connected;

    public bool CanConnect => !_isConnecting;

    public string StateText => _connection.State switch
    {
        ConnectionState.Connected => "Connected",
        ConnectionState.Connecting => "Connecting…",
        ConnectionState.Reconnecting => "Reconnecting…",
        _ => "Disconnected",
    };

    public string Status => _connectError ?? StateText;

    public Brush StatusBrush => _connection.State switch
    {
        ConnectionState.Connected => ConnectedBrush,
        ConnectionState.Disconnected => OfflineBrush,
        _ => PendingBrush,
    };

    public double DeckOpacity => IsConnected ? 1 : 0.5;

    // Keep the server-provided maximum, but adapt down on narrow phones so labels stay readable.
    public int DisplayColumns
    {
        get
        {
            if (_viewportWidth <= 0) return Math.Max(1, _columns);
            var adaptive = _viewportWidth switch
            {
                < 560 => 2,
                < 980 => 3,
                _ => 4,
            };
            var maxColumns = DeviceInfo.Current.Idiom == DeviceIdiom.Phone ? 3 : _columns;
            return Math.Max(1, Math.Min(Math.Min(_columns, adaptive), maxColumns));
        }
    }

    /// <summary>Connects to the remembered host once per launch, unless the user disconnected last.</summary>
    public Task TryAutoConnectAsync()
    {
        if (_autoConnectTried) return Task.CompletedTask;
        _autoConnectTried = true;

        return Preferences.Default.ContainsKey(UrlKey) && Preferences.Default.Get(AutoConnectKey, true)
            ? ConnectAsync()
            : Task.CompletedTask;
    }

    public async Task ConnectAsync()
    {
        if (_isConnecting) return;
        _autoConnectTried = true;

        var url = ServerUrl.Trim();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("ws" or "wss"))
        {
            _connectError = "Invalid URL";
            RaiseConnection();
            return;
        }

        // The code is only meaningful while the host is asking for one. It is sent for this attempt alone.
        var code = NeedsPairing && PairingCode.Trim() is { Length: > 0 } typed ? typed : null;

        _isConnecting = true;
        _connectError = null;
        RaiseConnection();
        try
        {
            await _connection.ConnectAsync(uri, GetClientName(), code, CancellationToken.None);
            Preferences.Default.Set(UrlKey, url);
            Preferences.Default.Set(AutoConnectKey, true);
            NeedsPairing = false;
        }
        catch (PairingRejectedException ex)
        {
            _connectError = ex.Message;
            NeedsPairing = true;
        }
        catch (Exception ex)
        {
            _connectError = $"Connect failed: {ex.Message}";
        }
        finally
        {
            PairingCode = string.Empty;
            _isConnecting = false;
            RaiseConnection();
        }
    }

    public async Task DisconnectAsync()
    {
        Preferences.Default.Set(AutoConnectKey, false);
        await _connection.DisconnectAsync();
        Buttons.Clear();
        RaiseConnection();
    }

    public Task<bool> PressAsync(DeckButton button) => _connection.PressAsync(button.Id, CancellationToken.None);

    public void UpdateViewportWidth(double width)
    {
        if (width <= 0) return;
        var before = DisplayColumns;
        _viewportWidth = width;
        if (DisplayColumns != before) Raise(nameof(DisplayColumns));
    }

    private void OnStateChanged(object? sender, ConnectionState state)
        => MainThread.BeginInvokeOnMainThread(RaiseConnection);

    private void OnPageReceived(object? sender, DeckPage page)
        => MainThread.BeginInvokeOnMainThread(() =>
        {
            // A page queued before the user disconnected must not repopulate the deck.
            if (_connection.State == ConnectionState.Disconnected) return;

            var before = DisplayColumns;
            _columns = page.Columns;
            if (DisplayColumns != before) Raise(nameof(DisplayColumns));

            DeckButtonSync.Apply(Buttons, page.Buttons.OrderBy(b => b.Row).ThenBy(b => b.Column).ToList());
        });

    private void OnErrorReceived(object? sender, ErrorMessage error)
        => MainThread.BeginInvokeOnMainThread(() => ErrorShown?.Invoke(this, error.Description));

    private void OnPairingRejected(object? sender, PairingRejectedException ex)
        => MainThread.BeginInvokeOnMainThread(() =>
        {
            _connectError = ex.Message;
            PairingCode = string.Empty;
            NeedsPairing = true;
            RaiseConnection();
            ReturnToConnectRequested?.Invoke(this, EventArgs.Empty);
        });

    private static string GetClientName()
    {
        var name = DeviceInfo.Current.Name;
        return string.IsNullOrWhiteSpace(name) ? "HomeDeck Client" : name;
    }

    private void RaiseConnection()
    {
        Raise(nameof(IsConnected));
        Raise(nameof(CanConnect));
        Raise(nameof(StateText));
        Raise(nameof(Status));
        Raise(nameof(StatusBrush));
        Raise(nameof(DeckOpacity));
    }

    private void Raise([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
