namespace Tilories.Logic;

/// <summary>Plain snapshot of a top-level window so rules can be tested without Windows.</summary>
public sealed record WindowInfo(
    long Hwnd,
    uint Style,
    uint ExStyle,
    string ClassName,
    bool HasOwner,
    bool IsCloaked,
    string? ProcessName,
    bool IsFullScreen,
    bool IsInvisibleProcess = false);

public static class IgnoreRules
{
    public const uint WS_CHILD = 0x40000000;
    public const uint WS_CAPTION = 0x00C00000;
    public const uint WS_EX_TOOLWINDOW = 0x00000080;
    public const uint WS_EX_NOACTIVATE = 0x08000000;

    public const string SelfProcessName = "tilories.exe";

    public static readonly IReadOnlySet<string> ShellClasses = new HashSet<string>(StringComparer.Ordinal)
    {
        "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Progman", "WorkerW",
        "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow", "ForegroundStaging",
    };

    /// <summary>Human-readable list of the built-in rules (for the settings window).</summary>
    public static readonly IReadOnlyList<string> Descriptions = new[]
    {
        "Child windows and windows with an owner (most dialogs)",
        "Tool windows and non-activating windows",
        "Windows without a title bar (popups, splash screens, menus, tooltips)",
        "Cloaked windows (hidden UWP / other virtual desktop)",
        "Shell windows (taskbar, desktop, system UI hosts)",
        "Tilories itself, and processes whose name can't be read (elevated)",
        "Full-screen windows",
    };

    public static bool ShouldIgnore(WindowInfo w, IPlacementStore store)
    {
        if (string.IsNullOrWhiteSpace(w.ProcessName)) return true;
        var name = PlacementStore.Normalize(w.ProcessName);
        if (name == SelfProcessName) return true;
        if (store.IsIgnored(name)) return true;
        if (w.IsInvisibleProcess) return true;
        if ((w.Style & WS_CHILD) != 0 || w.HasOwner) return true;
        if ((w.ExStyle & (WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE)) != 0) return true;
        if ((w.Style & WS_CAPTION) != WS_CAPTION) return true;
        if (w.IsCloaked) return true;
        if (ShellClasses.Contains(w.ClassName)) return true;
        if (w.IsFullScreen) return true;
        return false;
    }
}
