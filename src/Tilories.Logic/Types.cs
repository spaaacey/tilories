namespace Tilories.Logic;

public readonly record struct Point(int X, int Y);

public readonly record struct Rect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;
    public long Area => (long)Math.Max(0, Width) * Math.Max(0, Height);
}

public enum WindowState
{
    Normal,
    Maximized,
}

public sealed record SavedPlacement(
    Rect Rect,
    WindowState State,
    Point MaximizedPosition,
    int? RestoreDelayMs,
    DateTimeOffset UpdatedAt);
