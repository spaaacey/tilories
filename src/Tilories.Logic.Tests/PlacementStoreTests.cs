using Tilories.Logic;

namespace Tilories.Logic.Tests;

public sealed class PlacementStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "tilories-test-" + Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_dir, "tilories.json");

    public PlacementStoreTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static SavedPlacement Sp(int l = 10, int delay = 0, WindowState s = WindowState.Normal) =>
        new(new Rect(l, 20, l + 300, 400), s, new Point(-1, -2), delay == 0 ? null : delay,
            new DateTimeOffset(2026, 11, 27, 10, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task RoundTrip()
    {
        using var a = new PlacementStore();
        a.Load(FilePath);
        a.Put("chrome.exe", Sp(s: WindowState.Maximized));
        a.Ignore("foo.exe");
        a.Paused = true;
        a.DefaultRestoreDelayMs = 400;
        await a.FlushAsync();

        using var b = new PlacementStore();
        b.Load(FilePath);
        Assert.True(b.TryGet("chrome.exe", out var got));
        Assert.Equal(Sp(s: WindowState.Maximized), got);
        Assert.True(b.IsIgnored("foo.exe"));
        Assert.True(b.Paused);
        Assert.Equal(400, b.DefaultRestoreDelayMs);

        var json = await File.ReadAllTextAsync(FilePath);
        Assert.Contains("\"version\": 1", json);
        Assert.Contains("\"state\": \"Maximized\"", json);
    }

    [Fact]
    public void KeysAreCaseInsensitive()
    {
        using var s = new PlacementStore();
        s.Load(FilePath);
        s.Put("Chrome.EXE", Sp());
        Assert.True(s.TryGet("chrome.exe", out _));
        Assert.True(s.TryGet("CHROME.exe", out _));
        Assert.Contains("chrome.exe", s.Apps.Keys);
        s.Ignore("Foo.exe");
        Assert.True(s.IsIgnored("FOO.EXE"));
        s.Unignore("foo.EXE");
        Assert.False(s.IsIgnored("foo.exe"));
        Assert.True(s.Remove("CHROME.exe"));
        Assert.False(s.TryGet("chrome.exe", out _));
    }

    [Fact]
    public void PutKeepsExistingRestoreDelay()
    {
        using var s = new PlacementStore();
        s.Load(FilePath);
        s.Put("a.exe", Sp(delay: 0));
        s.SetRestoreDelay("a.exe", 900);
        s.Put("a.exe", Sp(l: 50, delay: 0));
        Assert.True(s.TryGet("a.exe", out var got));
        Assert.Equal(900, got.RestoreDelayMs);
        Assert.Equal(50, got.Rect.Left);
    }

    [Fact]
    public async Task CorruptFileIsBackedUpAndStoreStartsEmpty()
    {
        await File.WriteAllTextAsync(FilePath, "{ not json !!");
        using var s = new PlacementStore();
        s.Load(FilePath);
        Assert.Empty(s.Apps);
        Assert.False(File.Exists(FilePath));
        Assert.Single(Directory.GetFiles(_dir, "tilories.json.bad-*"));

        s.Put("a.exe", Sp());
        await s.FlushAsync();
        Assert.True(File.Exists(FilePath));
    }

    [Fact]
    public async Task AtomicWriteLeavesNoTempFile()
    {
        using var s = new PlacementStore();
        s.Load(FilePath);
        for (var i = 0; i < 5; i++)
        {
            s.Put("a.exe", Sp(l: i));
            await s.FlushAsync();
        }
        Assert.False(File.Exists(FilePath + ".tmp"));
        Assert.Equal(new[] { "tilories.json" }, Directory.GetFiles(_dir).Select(Path.GetFileName));
    }

    [Fact]
    public async Task SaveIsDebounced()
    {
        using var s = new PlacementStore(TimeSpan.FromMilliseconds(100));
        s.Load(FilePath);
        s.Put("a.exe", Sp());
        Assert.False(File.Exists(FilePath));
        for (var i = 0; i < 50 && !File.Exists(FilePath); i++) await Task.Delay(100);
        Assert.True(File.Exists(FilePath));
    }

    [Fact]
    public void ChangedFiresOnMutations()
    {
        using var s = new PlacementStore();
        s.Load(FilePath);
        var n = 0;
        s.Changed += (_, _) => n++;
        s.Put("a.exe", Sp());
        s.Ignore("b.exe");
        s.Paused = true;
        s.Remove("a.exe");
        Assert.Equal(4, n);
    }

    [Fact]
    public void ResolvePathPortableWhenFileExists()
    {
        var exe = Path.Combine(_dir, "exe");
        Directory.CreateDirectory(exe);
        var appData = Path.Combine(_dir, "appdata");
        Assert.Equal(Path.Combine(appData, "Tilories", "tilories.json"), PlacementStore.ResolvePath(exe, appData));
        File.WriteAllText(Path.Combine(exe, "tilories.json"), "{}");
        Assert.Equal(Path.Combine(exe, "tilories.json"), PlacementStore.ResolvePath(exe, appData));
    }
}
