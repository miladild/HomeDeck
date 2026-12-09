using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using HomeDeck.Core.Actions;
using HomeDeck.Core.Devices.Display;
using HomeDeck.Core.Pages;
using HomeDeck.Shared.Models;
using HomeDeck.Server;
using HomeDeck.Server.Pairing;
using Microsoft.Extensions.Options;
using Microsoft.Maui.ApplicationModel;
using DeckPage = HomeDeck.Shared.Models.Page;

namespace HomeDeck.Host.ViewModels;

/// <summary>
/// View model for the host's main page: shows where the server is listening,
/// how many clients are connected, and what monitors are visible.
/// </summary>
public sealed class ServerStatusViewModel : INotifyPropertyChanged
{
    private readonly HomeDeckServerOptions _options;
    private readonly ConnectionManager _connections;
    private readonly IDisplayController _displays;
    private readonly IMonitorSetupStore _setups;
    private readonly IPageRepository _pages;
    private readonly FilePageRepository _pageFile;
    private readonly IDeckService _deck;
    private readonly PairingService _pairing;
    private readonly SemaphoreSlim _editLock = new(1, 1);
    private int _refreshVersion;
    private string? _serverFailure;
    private string? _message;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Raised on the UI thread after the deck changed, so an open monitor panel can reload.</summary>
    public event EventHandler? DeckChanged;

    public ServerStatusViewModel(
        IOptions<HomeDeckServerOptions> options,
        ConnectionManager connections,
        IDisplayController displays,
        IMonitorSetupStore setups,
        IPageRepository pages,
        FilePageRepository pageFile,
        IDeckService deck,
        PairingService pairing)
    {
        _options = options.Value;
        _connections = connections;
        _displays = displays;
        _setups = setups;
        _pages = pages;
        _pageFile = pageFile;
        _deck = deck;
        _pairing = pairing;
        LocalAddresses = ReadLocalAddresses();
        _connections.ConnectionsChanged += OnConnectionsChanged;
        _pairing.Changed += (_, _) => MainThread.BeginInvokeOnMainThread(RaiseStatus);
        _deck.Changed += (_, _) => MainThread.BeginInvokeOnMainThread(() =>
        {
            _ = RefreshAsync();
            DeckChanged?.Invoke(this, EventArgs.Empty);
        });
        NetworkChange.NetworkAddressChanged += OnNetworkAddressChanged;
    }

    public string ServerName => _options.ServerName;
    public int Port => _options.Port;
    public IReadOnlyList<string> LocalAddresses { get; private set; }
    public string PrimaryHostAddress => LocalAddresses.Count > 0 ? LocalAddresses[0] : $"ws://127.0.0.1:{Port}/";
    public int ConnectedClients => _connections.Count;

    /// <summary>Why the server is not listening, or null when it is.</summary>
    public string? ServerFailure => _serverFailure;
    public bool ServerFailed => _serverFailure is not null;
    public bool ServerOk => _serverFailure is null;
    public string ListeningLabel => ServerFailed ? "Not listening" : PrimaryHostAddress;
    public string ConnectedClientsLabel => ConnectedClients == 1 ? "1 client" : $"{ConnectedClients} clients";

    /// <summary>The refusal or failure of the last thing the user did, or null.</summary>
    public string? ActionMessage => _message;

    /// <summary>
    /// Real errors win, and a rejected pages file stays on the line until the host restarts. When there is
    /// neither and no phone is paired yet, the line says how to pair one.
    /// </summary>
    public string StatusMessage
    {
        get
        {
            var error = _serverFailure is { } failure ? $"Server not running: {failure}" : _message;
            var line = string.Join("  ·  ", new[] { error, PageLoadWarning() }.Where(part => !string.IsNullOrEmpty(part)));
            if (line.Length > 0) return line;
            return _pairing.Devices.Count == 0 ? "No phone paired yet. Click Pair phone to connect one." : string.Empty;
        }
    }

    public string? StatusToolTip => StatusMessage is { Length: > 0 } message ? message : null;

    private string? PageLoadWarning()
    {
        try
        {
            return _pageFile.LoadWarning;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Reading it loads the file. RefreshAsync already reports a file that cannot be read.
            return null;
        }
    }

    public PairingService Pairing => _pairing;

    /// <summary>Enumerates the displays, so only call it when the monitor panel needs them.</summary>
    public IReadOnlyList<MonitorInfo> Monitors => _displays.ListMonitors();

    public ObservableCollection<DeckButton> Buttons { get; } = new();
    public IReadOnlyList<DeckPage> Pages { get; private set; } = Array.Empty<DeckPage>();

    private DeckPage? _activePage;
    public DeckPage? ActivePage
    {
        get => _activePage;
        set
        {
            if (value is null || value.Id == _activePage?.Id) return;
            _ = OpenPageAsync(value.Id);
        }
    }

    public bool CanEditTiles => _activePage?.Id != MonitorSetupsPageFactory.PageId;
    public bool ShowPageTools => Editing && CanEditTiles;
    public bool ShowDeletePage => ShowPageTools && _activePage is { Id: not "home" };
    public string PageEyebrow => CanEditTiles ? "PAGE" : "LIVE VIEW";
    public string DensityLabel => _activePage is not { } page
        ? string.Empty
        : $"{page.Columns}×{page.Rows} · {page.Buttons.Count} {(page.Buttons.Count == 1 ? "tile" : "tiles")}";
    public Profile ActiveProfile { get; } = new Profile("default", "Default Profile");
    public IReadOnlyList<Profile> Profiles { get; } = new[] { new Profile("default", "Default Profile") };

    private string? _selectAfterRefresh;
    private DeckButton? _selectedButton;
    public DeckButton? SelectedButton
    {
        get => _selectedButton;
        set { if (!ReferenceEquals(_selectedButton, value)) { _selectedButton = value; Raise(); } }
    }

    private bool _editing;
    public bool Editing
    {
        get => _editing;
        set
        {
            if (_editing == value) return;
            _editing = value;
            Raise();
            Raise(nameof(ShowPageTools));
            Raise(nameof(ShowDeletePage));
        }
    }

    public IList<ClientInfo> Clients => Array.Empty<ClientInfo>();
    public int Columns => _activePage?.Columns ?? 4;

    public IReadOnlyList<MonitorSetupItem> SetupItems => _setups.GetAll()
        .OrderByDescending(s => s.CreatedAtUtc)
        .Select(s => new MonitorSetupItem(
            s.Id,
            s.Name,
            s.Entries.Count(e => e.IsEnabled),
            s.Entries.Count,
            s.CreatedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm")))
        .ToArray();

    public void ReportStartupFailure(Exception exception)
    {
        _serverFailure = exception is SocketException socket
            ? socket.SocketErrorCode switch
            {
                SocketError.AddressAlreadyInUse => $"port {Port} is already in use by another program",
                SocketError.AccessDenied => $"Windows does not allow listening on port {Port}",
                _ => $"could not listen on port {Port}: {socket.Message}",
            }
            : exception.Message;
        Raise(nameof(ServerFailure));
        Raise(nameof(ServerFailed));
        Raise(nameof(ServerOk));
        Raise(nameof(ListeningLabel));
        RaiseStatus();
    }

    private void Report(string? message)
    {
        _message = message;
        RaiseStatus();
    }

    private void RaiseStatus()
    {
        Raise(nameof(StatusMessage));
        Raise(nameof(StatusToolTip));
    }

    public Task RefreshAsync() => GuardAsync(async () =>
    {
        var version = ++_refreshVersion;
        var page = await _deck.GetCurrentPageAsync(CancellationToken.None);
        var pages = await _pages.GetAllAsync(CancellationToken.None);
        if (version != _refreshVersion) return; // A newer refresh wins.

        if (!Pages.SequenceEqual(pages))
        {
            Pages = pages.ToArray();
            Raise(nameof(Pages));
        }

        var selectedId = _selectAfterRefresh ?? (_activePage?.Id == page.Id ? _selectedButton?.Id : null);
        _activePage = Pages.FirstOrDefault(p => p.Id == page.Id) ?? page;
        Raise(nameof(ActivePage));
        Raise(nameof(Columns));
        Raise(nameof(CanEditTiles));
        Raise(nameof(ShowPageTools));
        Raise(nameof(ShowDeletePage));
        Raise(nameof(PageEyebrow));
        Raise(nameof(DensityLabel));
        // The first read of the pages file is what sets its load warning.
        RaiseStatus();
        DeckButtonSync.Apply(Buttons, page.Buttons.OrderBy(b => b.Row).ThenBy(b => b.Column).ToArray());
        SelectedButton = selectedId is null ? null : Buttons.FirstOrDefault(b => b.Id == selectedId);
        if (SelectedButton?.Id == _selectAfterRefresh) _selectAfterRefresh = null;
    });

    public Task PressAsync(DeckButton button) => GuardAsync(async () =>
    {
        var result = await _deck.PressAsync(button.Id, CancellationToken.None);
        Report(result.Success ? null : result.Message ?? "Action failed.");
    });

    public Task OpenPageAsync(string pageId) => GuardAsync(async () =>
    {
        var result = await _deck.OpenPageAsync(pageId, CancellationToken.None);
        Report(result.Success ? null : result.Message ?? "Could not open the page.");
    });

    /// <summary>Persists the title, icon, color, kind and actions that differ between the two snapshots.</summary>
    public Task SaveTileAsync(DeckButton original, DeckButton updated) => GuardAsync(async () =>
    {
        await _editLock.WaitAsync();
        try
        {
            var pages = await _pages.GetAllAsync(CancellationToken.None);
            var page = pages.FirstOrDefault(p => p.Buttons.Any(b => b.Id == original.Id && DeckButtonSync.LooksSame(b, original)))
                ?? pages.FirstOrDefault(p => p.Id == _activePage?.Id && p.Buttons.Any(b => b.Id == original.Id));
            if (page is null)
            {
                // On an ordinary page the tile was just deleted, so there is nothing left to save.
                Report(CanEditTiles ? null : "This tile is generated and cannot be edited.");
                return;
            }

            var buttons = page.Buttons.Select(b => b.Id != original.Id ? b : b with
            {
                Title = updated.Title != original.Title ? updated.Title : b.Title,
                Icon = updated.Icon != original.Icon ? updated.Icon : b.Icon,
                Color = updated.Color != original.Color ? updated.Color : b.Color,
                Kind = updated.Kind != original.Kind ? updated.Kind : b.Kind,
                OnPress = ReferenceEquals(updated.OnPress, original.OnPress) ? b.OnPress : updated.OnPress,
            }).ToArray();
            await _pages.SaveAsync(page with { Buttons = buttons }, CancellationToken.None);
            Report(null);
            await _deck.NotifyChangedAsync(CancellationToken.None);
        }
        finally
        {
            _editLock.Release();
        }
    });

    public Task AddTileAsync() => EditShownPageAsync(page =>
    {
        var tile = NewTile($"tile-{Guid.NewGuid():N}", "New button", "⭐", "#0078D4");
        _selectAfterRefresh = tile.Id;
        return DeckEditing.AddButton(page, tile);
    });

    public Task DeleteTileAsync(DeckButton button) =>
        EditShownPageAsync(page => DeckEditing.RemoveButton(page, button.Id));

    public Task MoveTileAsync(DeckButton button, int offset) =>
        EditShownPageAsync(page => DeckEditing.MoveButton(page, button.Id, offset));

    public Task RenamePageAsync(string name) => EditShownPageAsync(page =>
        string.IsNullOrWhiteSpace(name) ? page : page with { Name = name.Trim() });

    public Task DeletePageAsync(string pageId) => GuardAsync(async () =>
    {
        await _editLock.WaitAsync();
        try
        {
            await _pages.DeleteAsync(pageId, CancellationToken.None);
            Report(null);
            await _deck.NotifyChangedAsync(CancellationToken.None);
        }
        finally
        {
            _editLock.Release();
        }
    });

    public Task AddSubpageAsync(string pageName)
    {
        if (string.IsNullOrWhiteSpace(pageName)) return Task.CompletedTask;
        var name = pageName.Trim();
        var newPageId = $"page-{Guid.NewGuid():N}";
        var back = NewTile($"back-{Guid.NewGuid():N}", "Back", "↩", "#605E5C",
            new ActionInvocation("homedeck.page.back", new Dictionary<string, string?>()));
        var open = NewTile($"open-{newPageId}", name, "📄", "#0078D4",
            new ActionInvocation("homedeck.page.open", new Dictionary<string, string?> { ["pageId"] = newPageId }));

        return EditShownPageAsync(
            current => DeckEditing.AddButton(current, open),
            () => _pages.SaveAsync(
                new DeckPage(newPageId, name, Columns, 4, new[] { back }), CancellationToken.None));
    }

    private static DeckButton NewTile(string id, string title, string icon, string color, params ActionInvocation[] actions) =>
        new(id, 0, 0, title, icon, color, null, Array.Empty<ButtonState>(), actions);

    /// <summary>
    /// Changes the page on screen and tells the phones. <paramref name="first"/> runs before the page is saved.
    /// </summary>
    private Task EditShownPageAsync(Func<DeckPage, DeckPage> change, Func<Task>? first = null) => GuardAsync(async () =>
    {
        if (!CanEditTiles || _activePage is not { } shown)
        {
            // The monitor view is generated, so a change would land on a page nobody sees.
            Report("Leave the monitor view to edit the deck.");
            return;
        }

        await _editLock.WaitAsync();
        try
        {
            if (await _pages.GetAsync(shown.Id, CancellationToken.None) is not { } page) return;
            var changed = change(page);
            if (ReferenceEquals(changed, page)) return;

            if (first is not null) await first();
            await _pages.SaveAsync(changed, CancellationToken.None);
            Report(null);
            await _deck.NotifyChangedAsync(CancellationToken.None);
        }
        finally
        {
            _editLock.Release();
        }
    });

    /// <summary>The pages, monitors or setups a tile action can point at.</summary>
    public IReadOnlyList<(string Value, string Label)> Choices(TileFieldKind kind)
    {
        switch (kind)
        {
            case TileFieldKind.Page:
                return Pages.Select(p => (p.Id, p.Name)).ToArray();
            case TileFieldKind.Setup:
                return _setups.GetAll().Select(s => (s.Id, s.Name)).ToArray();
            case TileFieldKind.Monitor:
                try
                {
                    return _displays.ListMonitors()
                        .Select(m => (m.DeviceName, $"{m.DeviceName.TrimStart('\\', '.')}  {m.FriendlyName}"))
                        .ToArray();
                }
                catch (Exception ex)
                {
                    Report(ex.Message);
                    return [];
                }
            default:
                return [];
        }
    }

    /// <summary>Turns the monitor on or off as the row's label asked, so a stale label can never flip it the other way.</summary>
    public Task SetMonitorAsync(string deviceName, bool enable) => ChangeMonitorsAsync(() =>
    {
        if (enable) _displays.EnableMonitor(deviceName);
        else _displays.DisableMonitor(deviceName);
        return null;
    });

    public Task ApplySetupAsync(string setupId) => ChangeMonitorsAsync(() =>
    {
        if (_setups.GetById(setupId) is not { } setup) return "Setup not found.";
        var result = MonitorSetupApplier.Apply(_displays, setup);
        return result.Success ? null : result.Message;
    });

    /// <summary>Runs a display change off the UI thread; a refusal is shown, never thrown.</summary>
    private Task ChangeMonitorsAsync(Func<string?> change) => GuardAsync(async () =>
    {
        string? refusal;
        try
        {
            refusal = await Task.Run(change);
        }
        catch (Exception ex)
        {
            refusal = ex.Message;
        }
        Report(refusal);
        await _deck.NotifyChangedAsync(CancellationToken.None);
    });

    public Task SaveSetupAsync(string name) => GuardAsync(async () =>
    {
        _setups.SaveCurrent(name, _displays.ListMonitors());
        await _deck.NotifyChangedAsync(CancellationToken.None);
    });

    public Task RenameSetupAsync(string setupId, string newName) => GuardAsync(async () =>
    {
        if (_setups.Rename(setupId, newName))
            await _deck.NotifyChangedAsync(CancellationToken.None);
    });

    public Task DeleteSetupAsync(string setupId) => GuardAsync(async () =>
    {
        if (_setups.Delete(setupId))
            await _deck.NotifyChangedAsync(CancellationToken.None);
    });

    private async Task GuardAsync(Func<Task> work)
    {
        try
        {
            await work();
        }
        catch (Exception ex)
        {
            Report(ex.Message);
        }
    }

    private void OnConnectionsChanged(object? sender, EventArgs e)
        => MainThread.BeginInvokeOnMainThread(() =>
        {
            Raise(nameof(ConnectedClients));
            Raise(nameof(ConnectedClientsLabel));
        });

    private void OnNetworkAddressChanged(object? sender, EventArgs e)
    {
        // Runs on a system thread. An exception that escapes it would end the host, so it is shown instead.
        try
        {
            var addresses = ReadLocalAddresses();
            MainThread.BeginInvokeOnMainThread(() =>
            {
                LocalAddresses = addresses;
                Raise(nameof(LocalAddresses));
                Raise(nameof(PrimaryHostAddress));
                Raise(nameof(ListeningLabel));
            });
        }
        catch (Exception ex)
        {
            MainThread.BeginInvokeOnMainThread(() => Report($"Could not read the network addresses: {ex.Message}"));
        }
    }

    private string[] ReadLocalAddresses()
        => GetLocalIPv4Addresses().Select(ip => $"ws://{ip}:{Port}/").ToArray();

    private void Raise([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    /// <summary>
    /// Addresses a phone on the LAN can reach: interfaces with an IPv4 default gateway. Virtual adapters
    /// (WSL, Hyper-V) have none, so they are skipped. When no interface has a gateway, every up interface is used.
    /// </summary>
    private static IReadOnlyList<IPAddress> GetLocalIPv4Addresses()
    {
        var up = NetworkInterface.GetAllNetworkInterfaces()
            .Where(ni => ni.OperationalStatus == OperationalStatus.Up
                && ni.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel))
            .ToList();

        var routed = up.Where(HasIPv4Gateway).SelectMany(UnicastIPv4).ToList();
        return routed.Count > 0 ? routed : up.SelectMany(UnicastIPv4).ToList();
    }

    private static bool HasIPv4Gateway(NetworkInterface ni)
        => ni.GetIPProperties().GatewayAddresses.Any(g =>
            g.Address.AddressFamily == AddressFamily.InterNetwork && g.Address.GetAddressBytes().Any(b => b != 0));

    private static IEnumerable<IPAddress> UnicastIPv4(NetworkInterface ni)
        => ni.GetIPProperties().UnicastAddresses
            .Select(u => u.Address)
            .Where(a => a.AddressFamily == AddressFamily.InterNetwork);
}

public sealed record MonitorSetupItem(
    string Id,
    string Name,
    int EnabledCount,
    int TotalCount,
    string CreatedLocal);
