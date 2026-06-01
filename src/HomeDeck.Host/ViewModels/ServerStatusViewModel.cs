using System.ComponentModel;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using HomeDeck.Core.Devices.Display;
using HomeDeck.Core.Pages;
using HomeDeck.Shared.Models;
using HomeDeck.Shared.Protocol;
using HomeDeck.Server;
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
    private readonly IMonitorAliasStore _aliases;
    private readonly IPageRepository _pages;
    private readonly IPageNavigationStack _nav;
    private readonly IButtonPressHandler _press;

    public event PropertyChangedEventHandler? PropertyChanged;

    public ServerStatusViewModel(
        IOptions<HomeDeckServerOptions> options,
        ConnectionManager connections,
        IDisplayController displays,
        IMonitorSetupStore setups,
        IMonitorAliasStore aliases,
        IPageRepository pages,
        IPageNavigationStack nav,
        IButtonPressHandler press)
    {
        _options = options.Value;
        _connections = connections;
        _displays = displays;
        _setups = setups;
        _aliases = aliases;
        _pages = pages;
        _nav = nav;
        _press = press;
        _connections.ConnectionsChanged += OnConnectionsChanged;
        Refresh();
    }

    public string ServerName => _options.ServerName;
    public int Port => _options.Port;
    public string ListeningOn => $"ws://0.0.0.0:{Port}/  (any interface)";

    public IReadOnlyList<string> LocalAddresses => GetLocalIPv4Addresses()
        .Select(ip => $"ws://{ip}:{Port}/")
        .ToArray();

    public int ConnectedClients => _connections.Count;

    public IReadOnlyList<MonitorInfo> Monitors => _displays.ListMonitors();
    public IReadOnlyList<DeckButton> Buttons { get; private set; } = Array.Empty<DeckButton>();
    public IReadOnlyList<DeckPage> Pages { get; private set; } = Array.Empty<DeckPage>();
    private DeckPage _activePage = null!;
    private bool _navigating;
    public DeckPage ActivePage
    {
        get => _activePage;
        set
        {
            if (value is null || _navigating || ReferenceEquals(_activePage, value)) return;
            _navigating = true;
            try
            {
                _nav.OpenPageAsync(value.Id, CancellationToken.None).GetAwaiter().GetResult();
                Refresh();
            }
            finally
            {
                _navigating = false;
            }
        }
    }
    public Profile ActiveProfile { get; private set; } = new Profile("default", "Default Profile");
    public IReadOnlyList<Profile> Profiles { get; private set; } = new[] { new Profile("default", "Default Profile") };
    private DeckButton? _selectedButton;
    public DeckButton? SelectedButton
    {
        get => _selectedButton;
        set { if (_selectedButton != value) { _selectedButton = value; Raise(); } }
    }
    private bool _editing;
    public bool Editing
    {
        get => _editing;
        set { if (_editing != value) { _editing = value; Raise(); } }
    }
    public string PrimaryHostAddress => LocalAddresses.FirstOrDefault() ?? "ws://127.0.0.1:8910/";
    public IList<ClientInfo> Clients => Array.Empty<ClientInfo>();

    public string CurrentPageName { get; private set; } = "Home";
    public IReadOnlyList<MonitorSetupItem> SetupItems { get; private set; } = Array.Empty<MonitorSetupItem>();
    private string _setupDraftName = string.Empty;
    public string SetupDraftName
    {
        get => _setupDraftName;
        set { if (_setupDraftName != value) { _setupDraftName = value; Raise(); } }
    }
    public int Columns => 4;

    public void Refresh()
    {
        var page = _pages.GetActiveAsync(CancellationToken.None).GetAwaiter().GetResult();
        _activePage = page;
        CurrentPageName = page.Name;
        Buttons = page.Buttons.OrderBy(b => b.Row).ThenBy(b => b.Column).ToArray();
        Pages = _pages.GetAllAsync(CancellationToken.None).GetAwaiter().GetResult().ToArray();
        SetupItems = _setups.GetAll()
            .OrderByDescending(s => s.CreatedAtUtc)
            .Select(s => new MonitorSetupItem(
                s.Id,
                s.Name,
                s.Entries.Count(e => e.IsEnabled),
                s.Entries.Count,
                s.CreatedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm")))
            .ToArray();
        Raise(nameof(ConnectedClients));
        Raise(nameof(Monitors));
        Raise(nameof(LocalAddresses));
        Raise(nameof(Buttons));
        Raise(nameof(Pages));
        Raise(nameof(ActivePage));
        Raise(nameof(CurrentPageName));
        Raise(nameof(SetupItems));
    }

    public async Task PressAsync(DeckButton button)
    {
        var page = await _pages.GetActiveAsync(CancellationToken.None).ConfigureAwait(false);
        await _press.HandleAsync(page.Id, button.Id, CancellationToken.None).ConfigureAwait(false);
        await RebuildAndBroadcastPageAsync().ConfigureAwait(false);
    }

    public async Task OpenPageAsync(string pageId)
    {
        await _nav.OpenPageAsync(pageId, CancellationToken.None).ConfigureAwait(false);
        await RebuildAndBroadcastPageAsync().ConfigureAwait(false);
    }

    public async Task AddSubpageAsync(string pageName)
    {
        if (string.IsNullOrWhiteSpace(pageName)) return;
        var current = await _pages.GetActiveAsync(CancellationToken.None).ConfigureAwait(false);
        var all = await _pages.GetAllAsync(CancellationToken.None).ConfigureAwait(false);
        var newPageId = $"page-{Guid.NewGuid():N}";

        var subPage = new DeckPage(
            newPageId,
            pageName.Trim(),
            current.Columns,
            current.Rows,
            new[]
            {
                new DeckButton(
                    Id: $"back-{Guid.NewGuid():N}",
                    Column: 0,
                    Row: 0,
                    Title: "Back",
                    Icon: "↩",
                    Color: "#605E5C",
                    CurrentStateId: null,
                    States: Array.Empty<ButtonState>(),
                    OnPress: new[]
                    {
                        new ActionInvocation("homedeck.page.back", new Dictionary<string, string?>())
                    })
            });
        await _pages.SaveAsync(subPage, CancellationToken.None).ConfigureAwait(false);

        var openButton = new DeckButton(
            Id: $"open-{newPageId}",
            Column: current.Buttons.Count % current.Columns,
            Row: current.Buttons.Count / current.Columns,
            Title: pageName.Trim(),
            Icon: "📄",
            Color: "#0078D4",
            CurrentStateId: null,
            States: Array.Empty<ButtonState>(),
            OnPress: new[]
            {
                new ActionInvocation("homedeck.page.open", new Dictionary<string, string?> { ["pageId"] = newPageId })
            });
        var updatedCurrent = current with { Buttons = current.Buttons.Concat(new[] { openButton }).ToArray() };
        await _pages.SaveAsync(updatedCurrent, CancellationToken.None).ConfigureAwait(false);
        await RebuildAndBroadcastPageAsync().ConfigureAwait(false);
    }

    public async Task SaveSetupAsync()
    {
        _setups.SaveCurrent(SetupDraftName, _displays.ListMonitors());
        SetupDraftName = string.Empty;
        await RebuildAndBroadcastPageAsync().ConfigureAwait(false);
    }

    public async Task ApplySetupAsync(string setupId)
    {
        var setup = _setups.GetById(setupId);
        if (setup is null) return;

        var current = _displays.ListMonitors().ToDictionary(m => m.DeviceName, StringComparer.OrdinalIgnoreCase);
        foreach (var entry in setup.Entries.Where(e => e.IsEnabled))
        {
            if (current.TryGetValue(entry.DeviceName, out var monitor) && !monitor.IsAttached)
                _displays.EnableMonitor(entry.DeviceName);
        }
        current = _displays.ListMonitors().ToDictionary(m => m.DeviceName, StringComparer.OrdinalIgnoreCase);
        foreach (var entry in setup.Entries.Where(e => !e.IsEnabled))
        {
            if (current.TryGetValue(entry.DeviceName, out var monitor) && monitor.IsAttached)
                _displays.DisableMonitor(entry.DeviceName);
        }
        await RebuildAndBroadcastPageAsync().ConfigureAwait(false);
    }

    public async Task RenameSetupAsync(string setupId, string newName)
    {
        if (_setups.Rename(setupId, newName))
            await RebuildAndBroadcastPageAsync().ConfigureAwait(false);
    }

    public async Task DeleteSetupAsync(string setupId)
    {
        if (_setups.Delete(setupId))
            await RebuildAndBroadcastPageAsync().ConfigureAwait(false);
    }

    public bool IsMonitorButton(DeckButton button)
        => button.OnPress.Any(a => string.Equals(a.ActionId, "homedeck.display.toggle", StringComparison.Ordinal));

    public async Task RenameMonitorButtonAsync(DeckButton button, string? newName)
    {
        if (button is null) return;
        var invocation = button.OnPress.FirstOrDefault(a => string.Equals(a.ActionId, "homedeck.display.toggle", StringComparison.Ordinal));
        if (invocation is null) return;
        if (!invocation.Parameters.TryGetValue("device", out var device) || string.IsNullOrWhiteSpace(device))
            return;
        _aliases.SetAlias(device, newName);
        await RebuildAndBroadcastPageAsync().ConfigureAwait(false);
    }

    private async Task RebuildAndBroadcastPageAsync()
    {
        var refreshed = await _pages.GetActiveAsync(CancellationToken.None).ConfigureAwait(false);
        await _connections.BroadcastAsync(new PageMessage(refreshed), CancellationToken.None).ConfigureAwait(false);
        MainThread.BeginInvokeOnMainThread(Refresh);
    }

    private void OnConnectionsChanged(object? sender, EventArgs e)
    {
        if (MainThread.IsMainThread)
            Raise(nameof(ConnectedClients));
        else
            MainThread.BeginInvokeOnMainThread(() => Raise(nameof(ConnectedClients)));
    }

    private void Raise([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private static IEnumerable<IPAddress> GetLocalIPv4Addresses()
    {
        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != OperationalStatus.Up)
            {
                continue;
            }
            if (ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
            {
                continue;
            }
            foreach (var ip in ni.GetIPProperties().UnicastAddresses)
            {
                if (ip.Address.AddressFamily == AddressFamily.InterNetwork)
                {
                    yield return ip.Address;
                }
            }
        }
    }
}

public sealed record MonitorSetupItem(
    string Id,
    string Name,
    int EnabledCount,
    int TotalCount,
    string CreatedLocal);

public sealed record PageListItem(string Id, string Name, int ButtonCount);
