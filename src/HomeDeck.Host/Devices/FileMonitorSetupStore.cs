using System.Text.Json;
using HomeDeck.Core.Devices.Display;

namespace HomeDeck.Host.Devices;

public sealed class FileMonitorSetupStore : IMonitorSetupStore, IMonitorAliasStore
{
    private readonly string _path;
    private readonly object _gate = new();
    private MonitorPersistence? _cache;

    public FileMonitorSetupStore()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HomeDeck");
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, "monitor-setups.json");
    }

    public IReadOnlyList<MonitorSetup> GetAll()
    {
        lock (_gate)
        {
            _cache ??= LoadUnsafe();
            return _cache.Setups.ToArray();
        }
    }

    public MonitorSetup SaveCurrent(string? name, IReadOnlyList<MonitorInfo> monitors)
    {
        var entries = monitors
            .Select(m => new MonitorSetupEntry(m.DeviceName, m.IsAttached))
            .ToArray();
        var setup = new MonitorSetup(
            Id: Guid.NewGuid().ToString("N"),
            Name: string.IsNullOrWhiteSpace(name) ? NextDefaultNameUnsafe() : name.Trim(),
            CreatedAtUtc: DateTimeOffset.UtcNow,
            Entries: entries);

        lock (_gate)
        {
            _cache ??= LoadUnsafe();
            _cache.Setups.Add(setup);
            SaveUnsafe(_cache);
        }
        return setup;
    }

    private string NextDefaultNameUnsafe()
    {
        _cache ??= LoadUnsafe();
        var max = 0;
        foreach (var s in _cache.Setups)
        {
            const string prefix = "Profile ";
            if (!s.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                continue;
            var suffix = s.Name[prefix.Length..].Trim();
            if (int.TryParse(suffix, out var n) && n > max)
                max = n;
        }
        return $"Profile {max + 1}";
    }

    public MonitorSetup? GetById(string id)
    {
        lock (_gate)
        {
            _cache ??= LoadUnsafe();
            return _cache.Setups.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.Ordinal));
        }
    }

    public bool Rename(string id, string newName)
    {
        if (string.IsNullOrWhiteSpace(newName))
            return false;
        lock (_gate)
        {
            _cache ??= LoadUnsafe();
            var idx = _cache.Setups.FindIndex(s => string.Equals(s.Id, id, StringComparison.Ordinal));
            if (idx < 0) return false;
            var existing = _cache.Setups[idx];
            _cache.Setups[idx] = existing with { Name = newName.Trim() };
            SaveUnsafe(_cache);
            return true;
        }
    }

    public bool Delete(string id)
    {
        lock (_gate)
        {
            _cache ??= LoadUnsafe();
            var removed = _cache.Setups.RemoveAll(s => string.Equals(s.Id, id, StringComparison.Ordinal)) > 0;
            if (removed) SaveUnsafe(_cache);
            return removed;
        }
    }

    public string? GetAlias(string deviceName)
    {
        lock (_gate)
        {
            _cache ??= LoadUnsafe();
            return _cache.MonitorAliases.TryGetValue(deviceName, out var alias) ? alias : null;
        }
    }

    public IReadOnlyDictionary<string, string> GetAllAliases()
    {
        lock (_gate)
        {
            _cache ??= LoadUnsafe();
            return new Dictionary<string, string>(_cache.MonitorAliases, StringComparer.OrdinalIgnoreCase);
        }
    }

    public void SetAlias(string deviceName, string? alias)
    {
        ArgumentException.ThrowIfNullOrEmpty(deviceName);
        lock (_gate)
        {
            _cache ??= LoadUnsafe();
            if (string.IsNullOrWhiteSpace(alias))
                _cache.MonitorAliases.Remove(deviceName);
            else
                _cache.MonitorAliases[deviceName] = alias.Trim();
            SaveUnsafe(_cache);
        }
    }

    private MonitorPersistence LoadUnsafe()
    {
        if (!File.Exists(_path))
            return new();
        try
        {
            var json = File.ReadAllText(_path);
            // Current shape.
            var wrapped = JsonSerializer.Deserialize<MonitorPersistence>(json);
            if (wrapped is not null)
            {
                wrapped.MonitorAliases ??= new(StringComparer.OrdinalIgnoreCase);
                wrapped.Setups ??= new();
                return wrapped;
            }

            // Backward compatibility: previously file was a raw setup array.
            var legacy = JsonSerializer.Deserialize<List<MonitorSetup>>(json) ?? new();
            return new MonitorPersistence { Setups = legacy };
        }
        catch
        {
            return new();
        }
    }

    private void SaveUnsafe(MonitorPersistence data)
    {
        var json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(_path, json);
    }

    private sealed class MonitorPersistence
    {
        public List<MonitorSetup> Setups { get; set; } = new();
        public Dictionary<string, string> MonitorAliases { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }
}

