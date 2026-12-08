using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using HomeDeck.Core.Persistence;
using HomeDeck.Shared.Protocol;

namespace HomeDeck.Server.Pairing;

/// <summary>
/// Decides which phones may connect. Holds the paired devices (persisted) and the short-lived
/// six-digit code that admits a new phone. Thread-safe: called from network and UI threads.
/// Events are raised outside the lock, on the thread that made the change.
/// </summary>
public sealed class PairingService
{
    private const string FileName = "paired-devices.json";
    private const int MaxDevices = 32;
    private const int MaxClientIdLength = 128;
    private const int MaxNameLength = 64;
    private const int MaxWrongAttempts = 5;
    private const string DefaultDeviceName = "Phone";
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(2);

    private readonly object _sync = new();
    private readonly string _path;
    private readonly TimeProvider _time;
    private List<StoredDevice> _devices;
    private string? _code;
    private DateTimeOffset _codeExpiresUtc;
    private int _wrongAttempts;

    /// <param name="dataDirectory">Folder that holds <c>paired-devices.json</c>; created when missing.</param>
    /// <param name="timeProvider">Clock for code expiry. Defaults to the system clock.</param>
    public PairingService(string dataDirectory, TimeProvider? timeProvider = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(dataDirectory);
        _path = Path.Combine(dataDirectory, FileName);
        _time = timeProvider ?? TimeProvider.System;

        // Fallback runs when the file is missing or unusable. Only then is it written, so the server id is stored once.
        var needsSave = false;
        var state = JsonFile.Load(
            _path,
            () =>
            {
                needsSave = true;
                return new StateFile { ServerId = NewServerId() };
            },
            IsUsable);
        ServerId = state.ServerId;
        _devices = state.Devices.Where(IsUsableDevice).ToList();
        if (needsSave || _devices.Count != state.Devices.Count)
        {
            JsonFile.Save(_path, new StateFile { ServerId = ServerId, Devices = _devices });
        }
    }

    /// <summary>Raised after the device list or the code window changes.</summary>
    public event EventHandler? Changed;

    /// <summary>Raised after a device is removed. A null id means every device was removed.</summary>
    public event EventHandler<string?>? DeviceRemoved;

    /// <summary>Stable id of this host. Survives restarts.</summary>
    public string ServerId { get; }

    public IReadOnlyList<PairedDevice> Devices
    {
        get
        {
            lock (_sync)
            {
                return _devices.Select(d => new PairedDevice(d.ClientId, d.Name, d.PairedAtUtc)).ToArray();
            }
        }
    }

    public bool IsPairingOpen
    {
        get { lock (_sync) { return IsOpenLocked(); } }
    }

    public DateTimeOffset? PairingExpiresAtUtc
    {
        get { lock (_sync) { return IsOpenLocked() ? _codeExpiresUtc : null; } }
    }

    /// <summary>Starts a new pairing window with a fresh code. Replaces any open code.</summary>
    public string OpenPairing()
    {
        string code;
        lock (_sync)
        {
            code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
            _code = code;
            _codeExpiresUtc = _time.GetUtcNow() + CodeLifetime;
            _wrongAttempts = 0;
        }
        RaiseChanged();
        return code;
    }

    public void ClosePairing()
    {
        bool wasOpen;
        lock (_sync)
        {
            wasOpen = _code is not null;
            _code = null;
            _wrongAttempts = 0;
        }
        if (wasOpen)
        {
            RaiseChanged();
        }
    }

    /// <summary>True when <paramref name="proof"/> is the correct answer to this client's challenge.</summary>
    public bool VerifyProof(string clientId, string nonce, string? proof)
    {
        if (string.IsNullOrEmpty(clientId) || string.IsNullOrEmpty(nonce) || string.IsNullOrEmpty(proof))
        {
            return false;
        }

        lock (_sync)
        {
            var device = _devices.FirstOrDefault(d => d.ClientId == clientId);
            if (device is null)
            {
                return false;
            }

            string expected;
            try
            {
                expected = PairingProof.Compute(device.Token, nonce, clientId);
            }
            catch (FormatException)
            {
                return false;
            }
            return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(proof));
        }
    }

    /// <summary>
    /// Pairs <paramref name="clientId"/> when <paramref name="code"/> matches the open window.
    /// Returns the new token, or null. A success closes the window; the fifth wrong code closes it too.
    /// A missing code is not counted as a wrong one.
    /// </summary>
    public string? TryPair(string clientId, string clientName, string? code)
    {
        if (!IsValidClientId(clientId) || string.IsNullOrEmpty(code))
        {
            return null;
        }

        string? token = null;
        var changed = false;
        var evicted = new List<string>();
        lock (_sync)
        {
            if (!IsOpenLocked())
            {
                return null;
            }

            if (SameCode(code, _code!))
            {
                token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
                var device = new StoredDevice
                {
                    ClientId = clientId,
                    Name = NormalizeName(clientName),
                    Token = token,
                    PairedAtUtc = _time.GetUtcNow(),
                };
                var next = _devices.Where(d => d.ClientId != clientId).Append(device).ToList();
                while (next.Count > MaxDevices)
                {
                    // Oldest first. Their live connections must be dropped too, so they are reported below.
                    evicted.Add(next[0].ClientId);
                    next.RemoveAt(0);
                }
                SaveLocked(next);
                _code = null;
                _wrongAttempts = 0;
                changed = true;
            }
            else if (++_wrongAttempts >= MaxWrongAttempts)
            {
                _code = null;
                _wrongAttempts = 0;
                changed = true;
            }
        }

        foreach (var id in evicted)
        {
            DeviceRemoved?.Invoke(this, id);
        }
        if (changed)
        {
            RaiseChanged();
        }
        return token;
    }

    /// <summary>Forgets a device. Its live connections are dropped by the server. False when it was unknown.</summary>
    public bool Remove(string clientId)
    {
        bool removed;
        lock (_sync)
        {
            var next = _devices.Where(d => d.ClientId != clientId).ToList();
            removed = next.Count != _devices.Count;
            if (removed)
            {
                SaveLocked(next);
            }
        }

        if (removed)
        {
            DeviceRemoved?.Invoke(this, clientId);
            RaiseChanged();
        }
        return removed;
    }

    public void RemoveAll()
    {
        lock (_sync)
        {
            if (_devices.Count == 0)
            {
                return;
            }
            SaveLocked([]);
        }

        DeviceRemoved?.Invoke(this, null);
        RaiseChanged();
    }

    private bool IsOpenLocked() => _code is not null && _time.GetUtcNow() < _codeExpiresUtc;

    private void SaveLocked(List<StoredDevice> next)
    {
        JsonFile.Save(_path, new StateFile { ServerId = ServerId, Devices = next });
        _devices = next;
    }

    private void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

    private static bool SameCode(string candidate, string expected)
        => CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(candidate), Encoding.UTF8.GetBytes(expected));

    private static bool IsValidClientId(string? clientId)
        => !string.IsNullOrWhiteSpace(clientId) && clientId.Length <= MaxClientIdLength;

    private static string NormalizeName(string? name)
    {
        var trimmed = name?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return DefaultDeviceName;
        }
        return trimmed.Length <= MaxNameLength ? trimmed : trimmed[..MaxNameLength];
    }

    private static string NewServerId() => Guid.NewGuid().ToString("N");

    private static bool IsUsable(StateFile state)
        => !string.IsNullOrEmpty(state.ServerId) && state.Devices is not null;

    private static bool IsUsableDevice(StoredDevice device)
        => IsValidClientId(device.ClientId) && !string.IsNullOrEmpty(device.Token);

    /// <summary>On-disk shape. Public setters are required by the JSON serializer.</summary>
    private sealed class StateFile
    {
        public string ServerId { get; set; } = string.Empty;
        public List<StoredDevice> Devices { get; set; } = [];
    }

    private sealed class StoredDevice
    {
        public string ClientId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Token { get; set; } = string.Empty;
        public DateTimeOffset PairedAtUtc { get; set; }
    }
}
