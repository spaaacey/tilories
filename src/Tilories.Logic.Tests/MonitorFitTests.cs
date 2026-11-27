using Tilories.Logic;

namespace Tilories.Logic.Tests;

public sealed class MonitorFitTests
{
    private static readonly Rect M1 = new(0, 0, 1920, 1040);
    private static readonly Rect M2 = new(1920, 0, 3840, 1040);
    private static readonly Rect Left = new(-1920, 0, 0, 1040);

    [Fact]
    public void FullyVisibleUnchanged()
    {
        var r = new Rect(100, 100, 900, 700);
        Assert.Equal(r, MonitorFit.Clamp(r, new[] { M1 }, 0));
    }

    [Fact]
    public void ExactlyHalfVisibleUnchanged()
    {
        // 800 wide, 400 px on screen = 50%
        var r = new Rect(1520, 100, 2320, 700);
        Assert.Equal(r, MonitorFit.Clamp(r, new[] { M1 }, 0));
    }

    [Fact]
    public void LessThanHalfVisibleIsMoved()
    {
        var r = new Rect(1521, 100, 2321, 700);
        var got = MonitorFit.Clamp(r, new[] { M1 }, 0);
        Assert.Equal(new Rect(1120, 100, 1920, 700), got);
    }

    [Fact]
    public void MonitorGoneMovesToNearest()
    {
        // Saved on a third monitor to the right of M2; M2 is nearest.
        var r = new Rect(4000, 100, 4800, 700);
        var got = MonitorFit.Clamp(r, new[] { M1, M2 }, 0);
        Assert.Equal(new Rect(3040, 100, 3840, 700), got);
    }

    [Fact]
    public void MonitorGoneFallsBackToOnlyMonitor()
    {
        var r = new Rect(2000, 100, 2800, 700);
        Assert.Equal(new Rect(1120, 100, 1920, 700), MonitorFit.Clamp(r, new[] { M1 }, 0));
    }

    [Fact]
    public void TooBigIsShrunk()
    {
        var r = new Rect(3000, -50, 5000, 2000);
        var got = MonitorFit.Clamp(r, new[] { M1 }, 0);
        Assert.Equal(M1, got);
        Assert.Equal(1920, got.Width);
        Assert.Equal(1040, got.Height);
    }

    [Fact]
    public void NegativeCoordinatesOnLeftMonitorUnchanged()
    {
        var r = new Rect(-1500, 100, -700, 700);
        Assert.Equal(r, MonitorFit.Clamp(r, new[] { M1, Left }, 0));
    }

    [Fact]
    public void LeftMonitorGoneMovesToPrimary()
    {
        var r = new Rect(-1500, 100, -700, 700);
        Assert.Equal(new Rect(0, 100, 800, 700), MonitorFit.Clamp(r, new[] { M1 }, 0));
    }

    [Fact]
    public void TieBetweenMonitorsPrefersPrimary()
    {
        // Center at x=1920 y=2000: equal distance from M1 and M2 (below the seam).
        var r = new Rect(1820, 1900, 2020, 2100);
        var got = MonitorFit.Clamp(r, new[] { M1, M2 }, 1);
        Assert.True(M2.Left <= got.Left && got.Right <= M2.Right);
        Assert.True(got.Bottom <= M2.Bottom);
    }

    [Fact]
    public void NoMonitorsReturnsSaved()
    {
        var r = new Rect(1, 2, 3, 4);
        Assert.Equal(r, MonitorFit.Clamp(r, Array.Empty<Rect>(), 0));
    }
}
