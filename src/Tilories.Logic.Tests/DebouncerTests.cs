using Tilories.Logic;

namespace Tilories.Logic.Tests;

public sealed class DebouncerTests
{
    private sealed class FakeScheduler : IScheduler
    {
        private sealed class Entry : IDisposable
        {
            public required Action Callback;
            public bool Cancelled;
            public void Dispose() => Cancelled = true;
        }

        private readonly List<Entry> _entries = new();

        public IDisposable Schedule(TimeSpan delay, Action callback)
        {
            var e = new Entry { Callback = callback };
            _entries.Add(e);
            return e;
        }

        /// <summary>Fires every scheduled, not-cancelled callback (simulates time passing).</summary>
        public void Advance()
        {
            foreach (var e in _entries.ToArray())
                if (!e.Cancelled) e.Callback();
            _entries.Clear();
        }
    }

    [Fact]
    public void BurstCoalescesToOneCall()
    {
        var sched = new FakeScheduler();
        using var d = new Debouncer(scheduler: sched);
        var n = 0;
        for (var i = 0; i < 10; i++) d.Trigger(1, () => n++);
        sched.Advance();
        Assert.Equal(1, n);
    }

    [Fact]
    public void LastActionWins()
    {
        var sched = new FakeScheduler();
        using var d = new Debouncer(scheduler: sched);
        var got = 0;
        d.Trigger(1, () => got = 1);
        d.Trigger(1, () => got = 2);
        sched.Advance();
        Assert.Equal(2, got);
    }

    [Fact]
    public void KeysAreIndependent()
    {
        var sched = new FakeScheduler();
        using var d = new Debouncer(scheduler: sched);
        var fired = new List<long>();
        d.Trigger(1, () => fired.Add(1));
        d.Trigger(2, () => fired.Add(2));
        sched.Advance();
        Assert.Equal(new long[] { 1, 2 }, fired.Order());
    }

    [Fact]
    public void CancelPreventsCall()
    {
        var sched = new FakeScheduler();
        using var d = new Debouncer(scheduler: sched);
        var n = 0;
        d.Trigger(1, () => n++);
        d.Cancel(1);
        sched.Advance();
        Assert.Equal(0, n);
    }

    [Fact]
    public void CanTriggerAgainAfterFiring()
    {
        var sched = new FakeScheduler();
        using var d = new Debouncer(scheduler: sched);
        var n = 0;
        d.Trigger(1, () => n++);
        sched.Advance();
        d.Trigger(1, () => n++);
        sched.Advance();
        Assert.Equal(2, n);
    }

    [Fact]
    public async Task RealTimerFiresOnce()
    {
        using var d = new Debouncer(TimeSpan.FromMilliseconds(50));
        var n = 0;
        for (var i = 0; i < 5; i++) d.Trigger(7, () => Interlocked.Increment(ref n));
        await Task.Delay(400);
        Assert.Equal(1, n);
    }
}
