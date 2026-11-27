namespace Tilories.Logic;

public interface IScheduler
{
    /// <summary>Runs the callback once after the delay; dispose the result to cancel.</summary>
    IDisposable Schedule(TimeSpan delay, Action callback);
}

public sealed class TimerScheduler : IScheduler
{
    public IDisposable Schedule(TimeSpan delay, Action callback) =>
        new Timer(_ => callback(), null, delay, Timeout.InfiniteTimeSpan);
}

/// <summary>Per-key (window handle) debouncer: only the last trigger within the delay fires.</summary>
public sealed class Debouncer : IDisposable
{
    private readonly TimeSpan _delay;
    private readonly IScheduler _scheduler;
    private readonly object _lock = new();
    private readonly Dictionary<long, (IDisposable Handle, object Token)> _pending = new();

    public Debouncer(TimeSpan? delay = null, IScheduler? scheduler = null)
    {
        _delay = delay ?? TimeSpan.FromMilliseconds(500);
        _scheduler = scheduler ?? new TimerScheduler();
    }

    /// <summary>The action runs on the scheduler's thread; marshal to the UI thread yourself if needed.</summary>
    public void Trigger(long key, Action action)
    {
        var token = new object();
        lock (_lock)
        {
            if (_pending.Remove(key, out var old)) old.Handle.Dispose();
            var handle = _scheduler.Schedule(_delay, () =>
            {
                lock (_lock)
                {
                    if (!_pending.TryGetValue(key, out var cur) || !ReferenceEquals(cur.Token, token)) return;
                    _pending.Remove(key);
                    cur.Handle.Dispose();
                }
                action();
            });
            _pending[key] = (handle, token);
        }
    }

    public void Cancel(long key)
    {
        lock (_lock)
        {
            if (_pending.Remove(key, out var old)) old.Handle.Dispose();
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            foreach (var p in _pending.Values) p.Handle.Dispose();
            _pending.Clear();
        }
    }
}
