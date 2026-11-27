using Tilories.Logic;

namespace Tilories.Logic.Tests;

public sealed class IgnoreRulesTests
{
    private const uint Normal = IgnoreRules.WS_CAPTION | 0x10000000; // caption + visible

    private static WindowInfo Good() =>
        new(1, Normal, 0, "Notepad", false, false, "notepad.exe", false);

    private static bool Ignored(WindowInfo w, PlacementStore? store = null) =>
        IgnoreRules.ShouldIgnore(w, store ?? new PlacementStore());

    [Fact] public void NormalWindowIsNotIgnored() => Assert.False(Ignored(Good()));

    [Fact] public void ChildIgnored() => Assert.True(Ignored(Good() with { Style = Normal | IgnoreRules.WS_CHILD }));
    [Fact] public void OwnedIgnored() => Assert.True(Ignored(Good() with { HasOwner = true }));
    [Fact] public void ToolWindowIgnored() => Assert.True(Ignored(Good() with { ExStyle = IgnoreRules.WS_EX_TOOLWINDOW }));
    [Fact] public void NoActivateIgnored() => Assert.True(Ignored(Good() with { ExStyle = IgnoreRules.WS_EX_NOACTIVATE }));
    [Fact] public void NoCaptionIgnored() => Assert.True(Ignored(Good() with { Style = 0x10000000 }));
    [Fact] public void BorderOnlyIsNotACaption() => Assert.True(Ignored(Good() with { Style = 0x00800000 }));
    [Fact] public void CloakedIgnored() => Assert.True(Ignored(Good() with { IsCloaked = true }));
    [Fact] public void FullScreenIgnored() => Assert.True(Ignored(Good() with { IsFullScreen = true }));
    [Fact] public void InvisibleProcessIgnored() => Assert.True(Ignored(Good() with { IsInvisibleProcess = true }));
    [Fact] public void SelfIgnored() => Assert.True(Ignored(Good() with { ProcessName = "Tilories.exe" }));
    [Fact] public void UnreadableProcessIgnored()
    {
        Assert.True(Ignored(Good() with { ProcessName = null }));
        Assert.True(Ignored(Good() with { ProcessName = "" }));
    }

    [Fact]
    public void UserIgnoreListIgnoredCaseInsensitively()
    {
        var store = new PlacementStore();
        store.Ignore("notepad.exe");
        Assert.True(Ignored(Good() with { ProcessName = "NOTEPAD.EXE" }, store));
        Assert.False(Ignored(Good() with { ProcessName = "other.exe" }, store));
    }

    [Theory]
    [InlineData("Shell_TrayWnd")]
    [InlineData("Shell_SecondaryTrayWnd")]
    [InlineData("Progman")]
    [InlineData("WorkerW")]
    [InlineData("Windows.UI.Core.CoreWindow")]
    [InlineData("XamlExplorerHostIslandWindow")]
    [InlineData("ForegroundStaging")]
    public void ShellClassesIgnored(string cls) => Assert.True(Ignored(Good() with { ClassName = cls }));

    [Fact] public void OtherClassNotIgnored() => Assert.False(Ignored(Good() with { ClassName = "Chrome_WidgetWin_1" }));
}
