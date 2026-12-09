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
    private string? _pageId;
    private Uri? _sessionUrl;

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
        _connection.AttemptFailed += OnAttemptFailed;
        Buttons.CollectionChanged += (_, _) => Raise(nameof(HasNoTiles));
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
        set
        {
            if (_serverUrl == value) return;
            _serverUrl = value;
            Raise();

            // Typing another address ends the attempts on the old one, so they cannot take over mid-edit.
            if (!_isConnecting && _connection.State is ConnectionState.Connecting or ConnectionState.Reconnecting)
            {
                _ = StopRetryingAsync();
            }
        }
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

    /// <summary>True while there is a session to end: connected, connecting or retrying.</summary>
    public bool CanDisconnect => _connection.State != ConnectionState.Disconnected;

    public bool HasNoTiles => Buttons.Count == 0;

    public bool CanOpenConnect => !IsConnected;

    public string EmptyTitle => _connection.State switch
    {
        ConnectionState.Connected => "No tiles on this page",
        ConnectionState.Disconnected => "Not connected",
        _ => StateText,
    };

    public string EmptyDetail => _connectError
        ?? (_connection.State == ConnectionState.Disconnected ? "Connect to your PC to see your deck." : string.Empty);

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

    /// <summary>
    /// Once per launch, starts connecting to the remembered host unless the user disconnected last.
    /// Keeps retrying, so the PC app may start later.
    /// </summary>
    public Task TryAutoConnectAsync()
    {
        if (_autoConnectTried) return Task.CompletedTask;
        _autoConnectTried = true;

        if (!Preferences.Default.ContainsKey(UrlKey) || !Preferences.Default.Get(AutoConnectKey, true)
            || !HostUrl.TryNormalize(ServerUrl, out var url))
        {
            return Task.CompletedTask;
        }

        _sessionUrl = url;
        return _connection.KeepConnectingAsync(url, GetClientName());
    }

    /// <summary>One attempt the user asked for. True when the host accepted this phone.</summary>
    public async Task<bool> ConnectAsync()
    {
        if (_isConnecting) return false;
        _autoConnectTried = true;

        if (!HostUrl.TryNormalize(ServerUrl, out var uri))
        {
            _connectError = HostUrl.InvalidMessage;
            RaiseConnection();
            return false;
        }

        // Show the address that is really used, without ending any session as typing would.
        _serverUrl = uri.ToString();
        Raise(nameof(ServerUrl));
        _sessionUrl = uri;

        // The code is only meaningful while the host is asking for one. It is sent for this attempt alone.
        var code = NeedsPairing && PairingCode.Trim() is { Length: > 0 } typed ? typed : null;

        _isConnecting = true;
        _connectError = null;
        ClearDeck();
        RaiseConnection();
        try
        {
            await _connection.ConnectAsync(uri, GetClientName(), code, CancellationToken.None);
            Preferences.Default.Set(UrlKey, uri.ToString());
            Preferences.Default.Set(AutoConnectKey, true);
            NeedsPairing = false;
            return true;
        }
        catch (PairingRejectedException ex)
        {
            _connectError = ex.Message;
            NeedsPairing = true;
            ClearDeck();
        }
        catch (OperationCanceledException)
        {
            // The user disconnected while the attempt was running.
            ClearDeck();
        }
        catch (Exception ex)
        {
            _connectError = ConnectErrorMessage.Describe(ex, uri);
            ClearDeck();

            // A host paired before is worth waiting for. Not while a code is wanted: only the user can supply it.
            // Edits made during the attempt were ignored, so retry only the address still in the field.
            if (!NeedsPairing && IsRememberedHost(uri) && IsFieldAddress(uri))
            {
                Preferences.Default.Set(AutoConnectKey, true);
                _connectError = Retrying(_connectError);
                await _connection.KeepConnectingAsync(uri, GetClientName());
            }
        }
        finally
        {
            PairingCode = string.Empty;
            _isConnecting = false;
            RaiseConnection();
        }

        return false;
    }

    public async Task DisconnectAsync()
    {
        Preferences.Default.Set(AutoConnectKey, false);
        _connectError = null;
        await _connection.DisconnectAsync();
        ClearDeck();
        RaiseConnection();
    }

    public Task<bool> PressAsync(DeckButton button) => _connection.PressAsync(button.Id, CancellationToken.None);

    /// <summary>The tile a system Back gesture should press, or null when Back should leave the app.</summary>
    public DeckButton? FindBackButton() => IsConnected ? DeckBackNavigation.FindBackButton(_pageId, Buttons) : null;

    public void UpdateViewportWidth(double width)
    {
        if (width <= 0) return;
        var before = DisplayColumns;
        _viewportWidth = width;
        if (DisplayColumns != before) Raise(nameof(DisplayColumns));
    }

    private void OnStateChanged(object? sender, ConnectionState state)
        => MainThread.BeginInvokeOnMainThread(() =>
        {
            if (IsConnected)
            {
                _connectError = null;
                NeedsPairing = false;
            }

            RaiseConnection();
        });

    private void OnAttemptFailed(object? sender, Exception error)
        => MainThread.BeginInvokeOnMainThread(() =>
        {
            // Late reports from a session that has since connected or ended are ignored.
            if (_isConnecting || _sessionUrl is null
                || _connection.State is ConnectionState.Connected or ConnectionState.Disconnected)
            {
                return;
            }

            _connectError = Retrying(ConnectErrorMessage.Describe(error, _sessionUrl));
            RaiseConnection();
        });

    private void OnPageReceived(object? sender, DeckPage page)
        => MainThread.BeginInvokeOnMainThread(() =>
        {
            // A page queued before the user disconnected must not repopulate the deck.
            if (_connection.State == ConnectionState.Disconnected) return;

            var before = DisplayColumns;
            _columns = page.Columns;
            if (DisplayColumns != before) Raise(nameof(DisplayColumns));

            _pageId = page.Id;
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
            ClearDeck();
            RaiseConnection();
            ReturnToConnectRequested?.Invoke(this, EventArgs.Empty);
        });

    private async Task StopRetryingAsync()
    {
        _connectError = null;
        ClearDeck();
        await _connection.DisconnectAsync();
        RaiseConnection();
    }

    private void ClearDeck()
    {
        _pageId = null;
        Buttons.Clear();
    }

    private static bool IsRememberedHost(Uri url) =>
        Preferences.Default.ContainsKey(UrlKey)
        && HostUrl.TryNormalize(Preferences.Default.Get(UrlKey, string.Empty), out var saved)
        && saved == url;

    private bool IsFieldAddress(Uri url) => HostUrl.TryNormalize(ServerUrl, out var typed) && typed == url;

    private static string Retrying(string message) => $"{message}\nRetrying…";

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
        Raise(nameof(CanDisconnect));
        Raise(nameof(CanOpenConnect));
        Raise(nameof(EmptyTitle));
        Raise(nameof(EmptyDetail));
    }

    private void Raise([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
