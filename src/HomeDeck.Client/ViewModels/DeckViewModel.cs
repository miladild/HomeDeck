using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using HomeDeck.Client.Networking;
using HomeDeck.Shared.Models;
using DeckPage = HomeDeck.Shared.Models.Page;

namespace HomeDeck.Client.ViewModels;

public sealed class DeckViewModel : INotifyPropertyChanged
{
    private readonly IHomeDeckClientConnection _connection;

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<DeckButton> Buttons { get; } = new();

    // 10.0.2.2 is the Android emulator's loopback to the host PC.
    // On a real phone, change this to your PC's LAN IP (e.g. ws://192.168.x.y:8910/).
    private string _serverUrl = "ws://10.0.2.2:8910/";
    public string ServerUrl
    {
        get => _serverUrl;
        set { if (_serverUrl != value) { _serverUrl = value; Raise(); } }
    }

    private string _status = "Disconnected";
    public string Status
    {
        get => _status;
        private set { if (_status != value) { _status = value; Raise(); } }
    }

    private bool _isConnected;
    public bool IsConnected
    {
        get => _isConnected;
        private set { if (_isConnected != value) { _isConnected = value; Raise(); Raise(nameof(CanConnect)); Raise(nameof(CanDisconnect)); } }
    }

    public bool CanConnect => !IsConnected;
    public bool CanDisconnect => IsConnected;

    private int _columns = 4;
    public int Columns
    {
        get => _columns;
        private set
        {
            if (_columns != value)
            {
                _columns = value;
                Raise();
                Raise(nameof(DisplayColumns));
                Raise(nameof(TileMinHeight));
                Raise(nameof(TileIconFontSize));
                Raise(nameof(TileTitleFontSize));
                Raise(nameof(TileTitleMaxLines));
            }
        }
    }

    private double _viewportWidth;
    public int DisplayColumns => ComputeDisplayColumns();
    public double TileMinHeight => DisplayColumns <= 2 ? 108 : DisplayColumns == 3 ? 92 : 82;
    public double TileIconFontSize => DisplayColumns <= 2 ? 17 : DisplayColumns == 3 ? 15 : 14;
    public double TileTitleFontSize => DisplayColumns <= 2 ? 12.5 : DisplayColumns == 3 ? 11.5 : 11;
    public int TileTitleMaxLines => DisplayColumns <= 2 ? 3 : 2;

    private string? _pageName;
    public string? PageName
    {
        get => _pageName;
        private set { if (_pageName != value) { _pageName = value; Raise(); } }
    }

    public DeckViewModel(IHomeDeckClientConnection connection)
    {
        _connection = connection;
        _connection.ConnectionChanged += OnConnectionChanged;
        _connection.PageReceived += OnPageReceived;
    }

    public async Task ConnectAsync()
    {
        if (!Uri.TryCreate(ServerUrl, UriKind.Absolute, out var uri))
        {
            Status = "Invalid URL";
            return;
        }

        try
        {
            Status = "Connecting…";
            await _connection.ConnectAsync(uri, GetClientName(), CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Status = $"Connect failed: {ex.Message}";
        }
    }

    public Task DisconnectAsync() => _connection.DisconnectAsync();

    public Task PressAsync(DeckButton button) => _connection.PressAsync(button.Id, CancellationToken.None);

    public void UpdateViewportWidth(double width)
    {
        if (width <= 0) return;
        _viewportWidth = width;
        Raise(nameof(DisplayColumns));
        Raise(nameof(TileMinHeight));
        Raise(nameof(TileIconFontSize));
        Raise(nameof(TileTitleFontSize));
        Raise(nameof(TileTitleMaxLines));
    }

    private void OnConnectionChanged(object? sender, bool connected)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            IsConnected = connected;
            Status = connected ? "Connected" : "Disconnected";
            if (!connected)
            {
                Buttons.Clear();
                PageName = null;
            }
        });
    }

    private void OnPageReceived(object? sender, DeckPage page)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            PageName = page.Name;
            Columns = page.Columns;
            Buttons.Clear();
            foreach (var button in page.Buttons.OrderBy(b => b.Row).ThenBy(b => b.Column))
            {
                Buttons.Add(button);
            }
            Status = $"Showing '{page.Name}' ({page.Buttons.Count} buttons)";
        });
    }

    private static string GetClientName()
    {
        try { return DeviceInfo.Current.Name; }
        catch { return "HomeDeck Client"; }
    }

    private void Raise([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private int ComputeDisplayColumns()
    {
        // Keep server-provided max, but adapt down on narrow phones so labels remain readable.
        if (_viewportWidth <= 0) return Columns;
        var adaptive = _viewportWidth switch
        {
            < 560 => 2,
            < 980 => 3,
            _ => 4,
        };
        var maxColumns = DeviceInfo.Current.Idiom == DeviceIdiom.Phone ? 3 : Columns;
        return Math.Max(1, Math.Min(Math.Min(Columns, adaptive), maxColumns));
    }
}
