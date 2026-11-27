using Tilories.Logic;

namespace Tilories.Logic.Tests;

public class WindowTrackerTests
{
    private sealed class FakeTime : TimeProvider
    {
        public long Now;
        public override long GetTimestamp() => Now;
        public override long TimestampFrequency => 1000;
    }

    [Fact]
    public void MarkSeen_true_only_first_time()
    {
        var t = new WindowTracker();
        Assert.True(t.MarkSeen(1));
        Assert.False(t.MarkSeen(1));
        Assert.True(t.MarkSeen(2));
    }

    [Fact]
    public void Grace_expires_after_period()
    {
        var time = new FakeTime();
        var t = new WindowTracker(TimeSpan.FromSeconds(2), time);
        Assert.False(t.InGrace(1));
        t.StartGrace(1);
        time.Now = 1999;
        Assert.True(t.InGrace(1));
        time.Now = 2000;
        Assert.False(t.InGrace(1));
    }

    [Fact]
    public void Grace_restart_extends()
    {
        var time = new FakeTime();
        var t = new WindowTracker(TimeSpan.FromSeconds(2), time);
        t.StartGrace(1);
        time.Now = 1500;
        t.StartGrace(1);
        time.Now = 3000;
        Assert.True(t.InGrace(1));
        time.Now = 3500;
        Assert.False(t.InGrace(1));
    }

    [Fact]
    public void Forget_clears_seen_and_grace()
    {
        var t = new WindowTracker();
        t.MarkSeen(1);
        t.StartGrace(1);
        t.Forget(1);
        Assert.False(t.IsSeen(1));
        Assert.False(t.InGrace(1));
        Assert.True(t.MarkSeen(1));
    }

    [Fact]
    public void Handles_are_independent()
    {
        var t = new WindowTracker();
        t.StartGrace(1);
        Assert.False(t.InGrace(2));
    }
}
