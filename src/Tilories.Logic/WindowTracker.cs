namespace Tilories.Logic;

/// <summary>
/// Per-window-handle bookkeeping for the watcher: which handles were already seen (restore once per handle)
/// and which are still inside the startup grace period (location changes are not saved).
/// </summary>
public sealed class WindowTracker
{
    public static readonly TimeSpan DefaultGracePeriod = TimeSpan.FromSeconds(2);

    private readonly TimeProvider _time;
    private readonly TimeSpan _grace;
    private readonly HashSet<long> _seen = new();
    private readonly Dictionary<long, long> _graceUntil = new(); // hwnd -> timestamp

    public WindowTracker(TimeSpan? gracePeriod = null, TimeProvider? time = null)
    {
        _grace = gracePeriod ?? DefaultGracePeriod;
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Marks the handle as seen. Returns true only the first time.</summary>
    public bool MarkSeen(long hwnd) => _seen.Add(hwnd);

    public bool IsSeen(long hwnd) => _seen.Contains(hwnd);

    /// <summary>Starts (or restarts) the grace period for the handle.</summary>
    public void StartGrace(long hwnd) =>
        _graceUntil[hwnd] = _time.GetTimestamp() + (long)(_grace.TotalSeconds * _time.TimestampFrequency);

    public bool InGrace(long hwnd)
    {
        if (!_graceUntil.TryGetValue(hwnd, out var until)) return false;
        if (_time.GetTimestamp() < until) return true;
        _graceUntil.Remove(hwnd);
        return false;
    }

    /// <summary>Forgets everything about the handle (window destroyed).</summary>
    public void Forget(long hwnd)
    {
        _seen.Remove(hwnd);
        _graceUntil.Remove(hwnd);
    }

    public int SeenCount => _seen.Count;
}
