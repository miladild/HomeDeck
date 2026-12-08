using System.Globalization;
using HomeDeck.Host.ViewModels;
using HomeDeck.Server.Pairing;

namespace HomeDeck.Host.Controls;

/// <summary>
/// Overlay that opens the pairing window: shows the code, the addresses to type on the phone and the
/// paired phones. It follows <see cref="PairingService.Changed"/> only while it is visible.
/// </summary>
public partial class PairingPanel : ContentView
{
    private const string EmptyCode = "------";
    private const string FallbackAddress = "ws://your-pc-ip:8910/";

    private ServerStatusViewModel? _vm;
    private PairingService? _pairing;
    private string? _code;
    private DateTimeOffset? _expiresUtc;
    // Keyed by pairing, not by phone: re-pairing a listed phone gives it a new PairedAtUtc, which counts as a new pairing.
    private HashSet<(string ClientId, DateTimeOffset PairedAtUtc)> _knownDevices = [];
    private string _status = string.Empty;
    // Bumped whenever a code is shown or the panel closes, so a queued expiry refresh for an older state does nothing.
    private int _generation;

    public PairingPanel()
    {
        InitializeComponent();
    }

    /// <summary>Opens a fresh pairing window and shows the panel.</summary>
    public void Show(ServerStatusViewModel vm)
    {
        _vm = vm;
        _pairing = vm.Pairing;
        _code = _pairing.OpenPairing();
        _expiresUtc = _pairing.PairingExpiresAtUtc;
        _knownDevices = _pairing.Devices.Select(PairingKey).ToHashSet();
        _status = string.Empty;
        Subscribe();
        IsVisible = true;
        Reload();
        ScheduleExpiryRefresh();
    }

    /// <summary>
    /// The service raises no event when a code runs out, so one refresh is queued just after the expiry time.
    /// A callback for an older code, or for a closed panel, sees a different generation and does nothing.
    /// </summary>
    private void ScheduleExpiryRefresh()
    {
        if (_expiresUtc is not { } expires)
        {
            return;
        }

        var generation = ++_generation;
        var delay = expires - DateTimeOffset.UtcNow + TimeSpan.FromMilliseconds(500);
        if (delay < TimeSpan.Zero)
        {
            delay = TimeSpan.Zero;
        }
        Dispatcher.DispatchDelayed(delay, () =>
        {
            if (generation == _generation)
            {
                Reload();
            }
        });
    }

    private void Subscribe()
    {
        Unsubscribe();
        if (_pairing is not null)
        {
            _pairing.Changed += OnPairingChanged;
        }
    }

    private void Unsubscribe()
    {
        if (_pairing is not null)
        {
            _pairing.Changed -= OnPairingChanged;
        }
    }

    // Raised on the network or UI thread, so it is marshalled to the UI thread.
    private void OnPairingChanged(object? sender, EventArgs e) => MainThread.BeginInvokeOnMainThread(Reload);

    private void Reload()
    {
        if (!IsVisible || _pairing is null || _vm is null)
        {
            return;
        }

        var devices = _pairing.Devices;
        var newlyPaired = devices.Where(d => !_knownDevices.Contains(PairingKey(d))).ToList();
        _knownDevices = devices.Select(PairingKey).ToHashSet();

        var open = _pairing.IsPairingOpen;
        if (newlyPaired.Count > 0)
        {
            _status = $"Paired: {newlyPaired[^1].Name}";
        }
        else if (!open && _code is not null && _status.Length == 0)
        {
            // The window closed without a pairing: either its time ran out or too many codes were wrong.
            _status = DateTimeOffset.UtcNow >= _expiresUtc ? "Code expired" : "Code closed. Click New code for another.";
        }

        CodeLabel.Text = open && _code is not null ? _code : EmptyCode;
        StatusLabel.Text = _status;
        AddressesLabel.Text = _vm.LocalAddresses.Count > 0 ? string.Join("\n", _vm.LocalAddresses) : FallbackAddress;
        DevicesList.ItemsSource = devices
            .Select(d => new PairedPhoneRow(
                d.ClientId,
                d.Name,
                d.PairedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)))
            .ToList();
    }

    private static (string ClientId, DateTimeOffset PairedAtUtc) PairingKey(PairedDevice device)
        => (device.ClientId, device.PairedAtUtc);

    private void OnNewCodeClicked(object? sender, EventArgs e)
    {
        if (_pairing is null)
        {
            return;
        }
        _code = _pairing.OpenPairing();
        _expiresUtc = _pairing.PairingExpiresAtUtc;
        _status = string.Empty;
        Reload();
        ScheduleExpiryRefresh();
    }

    private void OnRemoveClicked(object? sender, EventArgs e)
    {
        if (_pairing is null || sender is not Button { BindingContext: PairedPhoneRow row })
        {
            return;
        }
        try
        {
            // Removing drops the phone's live connection too; the server does that on DeviceRemoved.
            _pairing.Remove(row.ClientId);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The device list is unchanged when the save fails, so the row stays and the reason is shown.
            _status = $"Could not remove the phone: {ex.Message}";
        }
        Reload();
    }

    private void OnCloseClicked(object? sender, EventArgs e)
    {
        Unsubscribe();
        _pairing?.ClosePairing();
        _code = null;
        _generation++;
        IsVisible = false;
    }
}

/// <summary>One row of the paired phones list.</summary>
public sealed record PairedPhoneRow(string ClientId, string Name, string PairedLocal);
