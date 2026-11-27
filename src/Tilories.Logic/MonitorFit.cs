namespace Tilories.Logic;

public static class MonitorFit
{
    /// <summary>Returns the rect to apply. The saved value is never modified.</summary>
    public static Rect Clamp(Rect saved, IReadOnlyList<Rect> workAreas, int primaryIndex)
    {
        if (workAreas.Count == 0) return saved;
        if (primaryIndex < 0 || primaryIndex >= workAreas.Count) primaryIndex = 0;

        var area = saved.Area;
        if (area > 0)
        {
            foreach (var wa in workAreas)
            {
                if (Overlap(saved, wa) * 2 >= area) return saved;
            }
        }

        // Nearest work area to the rect's center; ties prefer the primary.
        var cx = ((long)saved.Left + saved.Right) / 2;
        var cy = ((long)saved.Top + saved.Bottom) / 2;
        var best = primaryIndex;
        var bestDist = Distance(workAreas[primaryIndex], cx, cy);
        for (var i = 0; i < workAreas.Count; i++)
        {
            var d = Distance(workAreas[i], cx, cy);
            if (d < bestDist) { best = i; bestDist = d; }
        }

        var target = workAreas[best];
        var w = Math.Min(Math.Max(saved.Width, 1), target.Width);
        var h = Math.Min(Math.Max(saved.Height, 1), target.Height);
        var left = Math.Clamp(saved.Left, target.Left, target.Right - w);
        var top = Math.Clamp(saved.Top, target.Top, target.Bottom - h);
        return new Rect(left, top, left + w, top + h);
    }

    private static long Overlap(Rect a, Rect b)
    {
        var w = Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left);
        var h = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top);
        return w <= 0 || h <= 0 ? 0 : (long)w * h;
    }

    private static long Distance(Rect r, long x, long y)
    {
        var dx = x < r.Left ? r.Left - x : x > r.Right ? x - r.Right : 0;
        var dy = y < r.Top ? r.Top - y : y > r.Bottom ? y - r.Bottom : 0;
        return dx * dx + dy * dy;
    }
}
