using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tilories.Logic;

public sealed class PlacementStore : IPlacementStore, IDisposable
{
    public const string FileName = "tilories.json";
    public const int CurrentVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly object _lock = new();
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly TimeSpan _saveDelay;
    private readonly Func<DateTimeOffset> _now;
    private readonly Dictionary<string, SavedPlacement> _apps = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _ignored = new(StringComparer.OrdinalIgnoreCase);
    private Timer? _timer;
    private string? _path;
    private bool _paused;
    private int _defaultDelay = 250;
    private bool _debugLog;
    private bool _dirty;

    public PlacementStore(TimeSpan? saveDelay = null, Func<DateTimeOffset>? now = null)
    {
        _saveDelay = saveDelay ?? TimeSpan.FromSeconds(1);
        _now = now ?? (() => DateTimeOffset.UtcNow);
    }

    public event EventHandler? Changed;

    public string? Path => _path;

    public bool Paused
    {
        get { lock (_lock) return _paused; }
        set { lock (_lock) { if (_paused == value) return; _paused = value; } Touch(); }
    }

    public int DefaultRestoreDelayMs
    {
        get { lock (_lock) return _defaultDelay; }
        set
        {
            value = Math.Max(0, value);
            lock (_lock) { if (_defaultDelay == value) return; _defaultDelay = value; }
            Touch();
        }
    }

    public bool DebugLog
    {
        get { lock (_lock) return _debugLog; }
    }

    public IReadOnlyDictionary<string, SavedPlacement> Apps
    {
        get { lock (_lock) return new Dictionary<string, SavedPlacement>(_apps, StringComparer.OrdinalIgnoreCase); }
    }

    public IReadOnlyCollection<string> IgnoredProcesses
    {
        get { lock (_lock) return _ignored.Order(StringComparer.Ordinal).ToArray(); }
    }

    public static string Normalize(string process) => process.Trim().ToLowerInvariant();

    public static string ResolvePath(string exeDir, string appDataDir)
    {
        var portable = System.IO.Path.Combine(exeDir, FileName);
        return File.Exists(portable)
            ? portable
            : System.IO.Path.Combine(appDataDir, "Tilories", FileName);
    }

    public bool TryGet(string process, out SavedPlacement placement)
    {
        lock (_lock) return _apps.TryGetValue(Normalize(process), out placement!);
    }

    public void Put(string process, SavedPlacement placement)
    {
        var key = Normalize(process);
        lock (_lock)
        {
            var delay = _apps.TryGetValue(key, out var existing) ? existing.RestoreDelayMs : placement.RestoreDelayMs;
            _apps[key] = placement with { RestoreDelayMs = delay };
        }
        Touch();
    }

    public bool Remove(string process)
    {
        bool removed;
        lock (_lock) removed = _apps.Remove(Normalize(process));
        if (removed) Touch();
        return removed;
    }

    public void SetRestoreDelay(string process, int? delayMs)
    {
        var key = Normalize(process);
        lock (_lock)
        {
            if (!_apps.TryGetValue(key, out var existing)) return;
            _apps[key] = existing with { RestoreDelayMs = delayMs };
        }
        Touch();
    }

    public void Ignore(string process)
    {
        bool added;
        lock (_lock) added = _ignored.Add(Normalize(process));
        if (added) Touch();
    }

    public void Unignore(string process)
    {
        bool removed;
        lock (_lock) removed = _ignored.Remove(Normalize(process));
        if (removed) Touch();
    }

    public bool IsIgnored(string process)
    {
        lock (_lock) return _ignored.Contains(Normalize(process));
    }

    /// <summary>Sets the file path and loads it. Missing file: start empty. Corrupt file: back up and start empty.</summary>
    public void Load(string path)
    {
        _path = path;
        ResetState();
        if (!File.Exists(path)) return;

        try
        {
            var json = File.ReadAllText(path);
            var data = JsonSerializer.Deserialize<FileModel>(json, JsonOptions)
                       ?? throw new JsonException("null document");
            lock (_lock)
            {
                _paused = data.Paused;
                _defaultDelay = data.DefaultRestoreDelayMs;
                _debugLog = data.DebugLog;
                foreach (var p in data.IgnoredProcesses ?? new()) _ignored.Add(Normalize(p));
                foreach (var (k, v) in data.Apps ?? new()) _apps[Normalize(k)] = v;
            }
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException or ArgumentException)
        {
            ResetState();
            var stamp = _now().ToUniversalTime().ToString("yyyyMMddTHHmmssfff");
            try { File.Move(path, $"{path}.bad-{stamp}", overwrite: true); } catch (IOException) { }
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void ResetState()
    {
        lock (_lock)
        {
            _apps.Clear();
            _ignored.Clear();
            _paused = false;
            _defaultDelay = 250;
            _debugLog = false;
        }
    }

    private void Touch()
    {
        lock (_lock)
        {
            _dirty = true;
            _timer ??= new Timer(_ => _ = FlushAsync(), null, Timeout.Infinite, Timeout.Infinite);
            _timer.Change(_saveDelay, Timeout.InfiniteTimeSpan);
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Writes now if there are unsaved changes (call on exit).</summary>
    public async Task FlushAsync()
    {
        string json;
        string path;
        lock (_lock)
        {
            _timer?.Change(Timeout.Infinite, Timeout.Infinite);
            if (!_dirty || _path is null) return;
            _dirty = false;
            path = _path;
            json = JsonSerializer.Serialize(new FileModel
            {
                Version = CurrentVersion,
                Paused = _paused,
                DefaultRestoreDelayMs = _defaultDelay,
                DebugLog = _debugLog,
                IgnoredProcesses = _ignored.Order(StringComparer.Ordinal).ToList(),
                Apps = new Dictionary<string, SavedPlacement>(_apps.OrderBy(kv => kv.Key, StringComparer.Ordinal)),
            }, JsonOptions);
        }

        await _writeLock.WaitAsync().ConfigureAwait(false);
        try
        {
            var dir = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var tmp = path + ".tmp";
            await File.WriteAllTextAsync(tmp, json).ConfigureAwait(false);
            File.Move(tmp, path, overwrite: true);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public void Dispose()
    {
        lock (_lock) { _timer?.Dispose(); _timer = null; }
    }

    private sealed class FileModel
    {
        public int Version { get; set; } = CurrentVersion;
        public bool Paused { get; set; }
        public int DefaultRestoreDelayMs { get; set; } = 250;
        public bool DebugLog { get; set; }
        public List<string>? IgnoredProcesses { get; set; } = new();
        public Dictionary<string, SavedPlacement>? Apps { get; set; } = new Dictionary<string, SavedPlacement>();
    }
}
