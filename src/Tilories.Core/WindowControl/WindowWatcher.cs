using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Tilories.Logic;
using static Tilories.Core.WindowControl.WinEventNative;
using CoreRect = Tilories.Core.Windows.Rect;
using CorePoint = Tilories.Core.Windows.Point;
using CoreState = Tilories.Core.Windows.WindowState;
using LogicRect = Tilories.Logic.Rect;
using LogicPoint = Tilories.Logic.Point;
using LogicState = Tilories.Logic.WindowState;

namespace Tilories.Core.WindowControl;

/// <summary>
/// Watches top-level windows with SetWinEventHook: restores a saved placement when a window first appears
/// and saves the placement when the user moves, resizes, maximizes or restores a window.
/// Must be created (and disposed) on the WinForms UI thread.
/// </summary>
public sealed class WindowWatcher : IDisposable
{
    private readonly IPlacementStore _store;
    private readonly Action<string>? _log;
    private readonly WindowTracker _tracker = new();
    private readonly Debouncer _debouncer = new();
    private readonly Control _ui = new();
    private readonly Dictionary<uint, string?> _processNames = new();
    private readonly List<IntPtr> _hooks = new();

    // Keep the delegate alive for as long as the hooks exist.
    private readonly WinEventProc _proc;
    private bool _disposed;

    public WindowWatcher(IPlacementStore store, Action<string>? log = null)
    {
        _store = store;
        _log = log;
        _proc = OnWinEvent;
        _ = _ui.Handle; // force handle creation on the UI thread so BeginInvoke works

        // Windows that already exist are never restored (e.g. when they re-show later).
        foreach (var h in Resizer.GetOpenWindows()) _tracker.MarkSeen(h.ToInt64());

        const uint flags = WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS;
        foreach (var evt in new[]
                 {
                     EVENT_OBJECT_SHOW, EVENT_OBJECT_DESTROY, EVENT_OBJECT_LOCATIONCHANGE,
                     EVENT_SYSTEM_MOVESIZEEND, EVENT_SYSTEM_MINIMIZEEND
                 })
        {
            var hook = SetWinEventHook(evt, evt, IntPtr.Zero, _proc, 0, 0, flags);
            if (hook == IntPtr.Zero) Debug($"SetWinEventHook failed for event 0x{evt:X}");
            else _hooks.Add(hook);
        }
    }

    /// <summary>Convenience passthrough to the store's paused flag (persisted).</summary>
    public bool Paused
    {
        get => _store.Paused;
        set => _store.Paused = value;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var h in _hooks) UnhookWinEvent(h);
        _hooks.Clear();
        _debouncer.Dispose();
        _ui.Dispose();
    }

    private void Debug(string message)
    {
        if (_log != null && _store.DebugLog) _log(message);
    }

    private void OnWinEvent(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (_disposed || hwnd == IntPtr.Zero || idObject != OBJID_WINDOW || idChild != 0) return;
        try
        {
            var id = hwnd.ToInt64();
            switch (evt)
            {
                case EVENT_OBJECT_DESTROY:
                    _tracker.Forget(id);
                    _debouncer.Cancel(id);
                    break;
                case EVENT_OBJECT_SHOW:
                    OnShow(hwnd);
                    break;
                case EVENT_SYSTEM_MOVESIZEEND:
                    _debouncer.Cancel(id);
                    Save(hwnd, "move/size end");
                    break;
                case EVENT_SYSTEM_MINIMIZEEND:
                case EVENT_OBJECT_LOCATIONCHANGE:
                    OnLocationChange(hwnd);
                    break;
            }
        }
        catch (Exception e)
        {
            Debug($"Event 0x{evt:X} on {hwnd} failed: {e.Message}");
        }
    }

    private bool IsTopLevel(IntPtr hwnd) => GetAncestor(hwnd, GA_ROOT) == hwnd && IsWindowVisible(hwnd);

    private void OnShow(IntPtr hwnd)
    {
        var id = hwnd.ToInt64();
        if (_tracker.IsSeen(id) || !IsTopLevel(hwnd)) return;

        var info = BuildInfo(hwnd);
        if (IgnoreRules.ShouldIgnore(info, _store))
        {
            Debug($"show {hwnd}: ignored ({info.ProcessName})");
            return;
        }

        _tracker.MarkSeen(id);
        _tracker.StartGrace(id);

        if (_store.Paused) return;
        var process = PlacementStore.Normalize(info.ProcessName!);
        if (!_store.TryGet(process, out var saved)) return;

        var delay = saved.RestoreDelayMs ?? _store.DefaultRestoreDelayMs;
        Debug($"show {hwnd}: restoring {process} in {delay} ms");
        Task.Delay(Math.Max(0, delay)).ContinueWith(_ =>
        {
            try
            {
                if (!_disposed) _ui.BeginInvoke(new Action(() => Restore(hwnd, process)));
            }
            catch (Exception)
            {
                // control disposed during shutdown
            }
        }, TaskScheduler.Default);
    }

    private void Restore(IntPtr hwnd, string process)
    {
        if (_disposed) return;
        try
        {
            var id = hwnd.ToInt64();
            if (!IsWindow(hwnd) || !IsWindowVisible(hwnd) || !_tracker.IsSeen(id)) return;
            if (_store.Paused || !_store.TryGet(process, out var saved)) return;

            var screens = Screen.AllScreens;
            var workAreas = screens
                .Select(s => new LogicRect(s.WorkingArea.Left, s.WorkingArea.Top, s.WorkingArea.Right, s.WorkingArea.Bottom))
                .ToList();
            var primary = Math.Max(0, Array.FindIndex(screens, s => s.Primary));
            var rect = MonitorFit.Clamp(saved.Rect, workAreas, primary);

            // Don't let the app's reaction to our move be saved.
            _tracker.StartGrace(id);
            Resizer.SetPlacement(hwnd,
                new CoreRect(rect.Left, rect.Top, rect.Right, rect.Bottom),
                new CorePoint(saved.MaximizedPosition.X, saved.MaximizedPosition.Y),
                saved.State == LogicState.Maximized ? CoreState.Maximized : CoreState.Normal);
            _tracker.StartGrace(id);
            Debug($"restored {process} {hwnd} to {rect} ({saved.State})");
        }
        catch (Exception e)
        {
            Debug($"restore {process} {hwnd} failed: {e.Message}");
        }
    }

    private void OnLocationChange(IntPtr hwnd)
    {
        var id = hwnd.ToInt64();
        if (_store.Paused || _tracker.InGrace(id)) return;
        if (!IsTopLevel(hwnd)) return;
        _debouncer.Trigger(id, () =>
        {
            try
            {
                if (!_disposed) _ui.BeginInvoke(new Action(() => Save(hwnd, "location change")));
            }
            catch (Exception)
            {
                // control disposed during shutdown
            }
        });
    }

    private void Save(IntPtr hwnd, string reason)
    {
        if (_disposed || _store.Paused) return;
        try
        {
            if (!IsWindow(hwnd) || !IsTopLevel(hwnd)) return;
            var info = BuildInfo(hwnd);
            if (IgnoreRules.ShouldIgnore(info, _store)) return;

            var placement = Resizer.GetPlacement(hwnd);
            if (placement.WindowState == CoreState.Minimized) return;

            var r = placement.Rect;
            var process = PlacementStore.Normalize(info.ProcessName!);
            var saved = new SavedPlacement(
                new LogicRect(r.Left, r.Top, r.Right, r.Bottom),
                placement.WindowState == CoreState.Maximized ? LogicState.Maximized : LogicState.Normal,
                new LogicPoint(placement.MaximizedPosition.X, placement.MaximizedPosition.Y),
                null,
                DateTimeOffset.UtcNow);
            _store.Put(process, saved);
            Debug($"saved {process} {hwnd} ({reason}): {saved.Rect} {saved.State}");
        }
        catch (Exception e)
        {
            Debug($"save {hwnd} failed: {e.Message}");
        }
    }

    private WindowInfo BuildInfo(IntPtr hwnd)
    {
        var style = (uint)(long)GetWindowLongPtr(hwnd, GWL_STYLE);
        var exStyle = (uint)(long)GetWindowLongPtr(hwnd, GWL_EXSTYLE);
        var cls = new StringBuilder(256);
        GetClassName(hwnd, cls, cls.Capacity);
        var hasOwner = GetWindow(hwnd, GW_OWNER) != IntPtr.Zero;
        var cloaked = DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out var c, sizeof(int)) == 0 && c != 0;
        var name = GetProcessName(hwnd);
        return new WindowInfo(
            hwnd.ToInt64(), style, exStyle, cls.ToString(), hasOwner, cloaked, name,
            IsFullScreen(hwnd),
            name != null && Resizer.IsInvisibleProcess(name));
    }

    private static bool IsFullScreen(IntPtr hwnd)
    {
        try
        {
            var bounds = Screen.FromHandle(hwnd).Bounds;
            var r = Resizer.GetRect(hwnd);
            return r.Right - r.Left == bounds.Width && r.Bottom - r.Top == bounds.Height;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Lowercase process file name, or null if unreadable (elevated). Cached per PID.</summary>
    private string? GetProcessName(IntPtr hwnd)
    {
        GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == 0) return null;

        // UWP windows live in ApplicationFrameHost: the real process differs per window, so don't cache those.
        if (_processNames.TryGetValue(pid, out var cached) && cached != "applicationframehost.exe") return cached;

        string? name;
        try
        {
            using var proc = Process.GetProcessById((int)pid);
            name = proc.MainModule?.ModuleName?.ToLowerInvariant();
            if (name == "applicationframehost.exe")
            {
                name = Resizer.GetRealProcessName(hwnd)?.ToLowerInvariant();
                _processNames[pid] = "applicationframehost.exe";
                return name;
            }
        }
        catch (Exception)
        {
            name = null; // elevated or gone
        }

        _processNames[pid] = name;
        return name;
    }
}
