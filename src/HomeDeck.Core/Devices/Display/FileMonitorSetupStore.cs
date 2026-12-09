using System.Globalization;
using HomeDeck.Core.Persistence;

namespace HomeDeck.Core.Devices.Display;

/// <summary>
/// Saved monitor setups and monitor aliases in <c>monitor-setups.json</c>. Current shape is
/// <c>{"Setups": [...], "MonitorAliases": {...}}</c>. A file that is a bare array of setups is the
/// original format and still loads; it is rewritten in the current shape on the next change.
/// </summary>
public sealed class FileMonitorSetupStore : IMonitorSetupStore, IMonitorAliasStore
{
    private readonly string _path;
    private readonly object _gate = new();
    private MonitorPersistence? _data;

    public FileMonitorSetupStore(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        _path = Path.Combine(directory, "monitor-setups.json");
    }

    public IReadOnlyList<MonitorSetup> GetAll()
    {
        lock (_gate)
        {
            return Current().Setups.ToArray();
        }
    }

    public MonitorSetup SaveCurrent(string? name, IReadOnlyList<MonitorInfo> monitors)
    {
        ArgumentNullException.ThrowIfNull(monitors);
        var entries = monitors
            .Select(m => new MonitorSetupEntry(m.DeviceName, m.IsAttached, m.MonitorId))
            .ToArray();

        // Naming and appending happen under one lock, so two saves never pick the same default name.
        lock (_gate)
        {
            var current = Current();
            var setup = new MonitorSetup(
                Id: Guid.NewGuid().ToString("N"),
                Name: string.IsNullOrWhiteSpace(name) ? NextDefaultName(current.Setups) : name.Trim(),
                CreatedAtUtc: DateTimeOffset.UtcNow,
                Entries: entries);

            var next = Copy(current);
            next.Setups.Add(setup);
            Commit(next);
            return setup;
        }
    }

    public MonitorSetup? GetById(string id)
    {
        lock (_gate)
        {
            return Current().Setups.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.Ordinal));
        }
    }

    public bool Rename(string id, string newName)
    {
        if (string.IsNullOrWhiteSpace(newName))
        {
            return false;
        }

        lock (_gate)
        {
            var current = Current();
            var index = current.Setups.FindIndex(s => string.Equals(s.Id, id, StringComparison.Ordinal));
            if (index < 0)
            {
                return false;
            }

            var next = Copy(current);
            next.Setups[index] = current.Setups[index] with { Name = newName.Trim() };
            Commit(next);
            return true;
        }
    }

    public bool Delete(string id)
    {
        lock (_gate)
        {
            var current = Current();
            if (!current.Setups.Any(s => string.Equals(s.Id, id, StringComparison.Ordinal)))
            {
                return false;
            }

            var next = Copy(current);
            next.Setups.RemoveAll(s => string.Equals(s.Id, id, StringComparison.Ordinal));
            Commit(next);
            return true;
        }
    }

    public string? GetAlias(string deviceName)
    {
        lock (_gate)
        {
            return Current().MonitorAliases.TryGetValue(deviceName, out var alias) ? alias : null;
        }
    }

    public IReadOnlyDictionary<string, string> GetAllAliases()
    {
        lock (_gate)
        {
            return new Dictionary<string, string>(Current().MonitorAliases, StringComparer.OrdinalIgnoreCase);
        }
    }

    public void SetAlias(string deviceName, string? alias)
    {
        ArgumentException.ThrowIfNullOrEmpty(deviceName);
        lock (_gate)
        {
            var current = Current();
            var next = Copy(current);
            if (string.IsNullOrWhiteSpace(alias))
            {
                next.MonitorAliases.Remove(deviceName);
            }
            else
            {
                next.MonitorAliases[deviceName] = alias.Trim();
            }

            Commit(next);
        }
    }

    /// <summary>Loads on first use. Nothing is written here.</summary>
    private MonitorPersistence Current()
    {
        _data ??= Load();
        return _data;
    }

    private MonitorPersistence Load()
    {
        if (!File.Exists(_path))
        {
            return new MonitorPersistence();
        }

        // JsonFile would treat a bare array as the wrong shape for the object, so route arrays first.
        var loaded = IsBareArray(_path)
            ? new MonitorPersistence { Setups = JsonFile.Load<List<MonitorSetup>>(_path, () => [], IsUsableSetupList) }
            : JsonFile.Load<MonitorPersistence>(_path, () => new MonitorPersistence(), IsUsable);

        return Normalize(loaded);
    }

    private void Commit(MonitorPersistence next)
    {
        JsonFile.Save(_path, next);
        _data = next;
    }

    /// <summary>Aliases are case-insensitive after load, as they are when created. Blank aliases are dropped.</summary>
    private static MonitorPersistence Normalize(MonitorPersistence loaded)
    {
        var aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (device, alias) in loaded.MonitorAliases)
        {
            if (!string.IsNullOrWhiteSpace(alias))
            {
                aliases[device] = alias.Trim();
            }
        }

        return new MonitorPersistence
        {
            Setups = loaded.Setups,
            MonitorAliases = aliases,
        };
    }

    private static MonitorPersistence Copy(MonitorPersistence source) => new()
    {
        Setups = [.. source.Setups],
        MonitorAliases = new Dictionary<string, string>(source.MonitorAliases, StringComparer.OrdinalIgnoreCase),
    };

    private static string NextDefaultName(IEnumerable<MonitorSetup> setups)
    {
        const string prefix = "Profile ";
        var max = 0;
        foreach (var setup in setups)
        {
            if (!setup.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var suffix = setup.Name[prefix.Length..].Trim();
            if (int.TryParse(suffix, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) && number > max)
            {
                max = number;
            }
        }

        return $"{prefix}{max + 1}";
    }

    private static bool IsBareArray(string path)
    {
        using var reader = new StreamReader(path);
        int next;
        do
        {
            next = reader.Read();
        }
        while (next != -1 && char.IsWhiteSpace((char)next));

        return next == '[';
    }

    private static bool IsUsable(MonitorPersistence data) =>
        data.Setups is not null
        && data.MonitorAliases is not null
        && IsUsableSetupList(data.Setups);

    private static bool IsUsableSetupList(List<MonitorSetup>? setups) =>
        setups is not null && setups.All(IsUsableSetup);

    private static bool IsUsableSetup(MonitorSetup? setup) =>
        setup is not null
        && setup.Id is not null
        && setup.Name is not null
        && setup.Entries is not null
        && setup.Entries.All(entry => entry is not null && entry.DeviceName is not null);

    private sealed class MonitorPersistence
    {
        public List<MonitorSetup> Setups { get; set; } = [];
        public Dictionary<string, string> MonitorAliases { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }
}
