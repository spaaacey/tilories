# Tilories plan

A Windows tray app that remembers where every app's window was last placed and puts it back there when the app opens again. It is a private fork of [caoyue/WindowResizer](https://github.com/caoyue/WindowResizer) (MIT, C#), which can already restore a window when it opens but only saves positions when you press a hotkey. Tilories saves positions automatically and drops everything else.

## Decisions (from grilling)

| # | Decision | Choice |
|---|---|---|
| Q1 | Approach | Fork WindowResizer (not AutoHotkey, not paid DeskSoft WindowManager, not from scratch) |
| Q2 | Which apps | **All apps**, plus an ignore list (built-in rules for dialogs/tool windows/popups, and any app you add) |
| Q3 | What counts as "same app" | **Process name only** (e.g. `chrome.exe`). Window titles are ignored |
| Q4 | When to save | When a move/resize finishes, and when a window is maximized or restored. Not on close |
| Q5 | Several windows from one app | **Every** window goes exactly to the saved spot, even stacked on top of each other |
| Q6 | Saved monitor not connected | Keep the size and move the window onto the nearest monitor (shrink if it doesn't fit). Leave the saved spot unchanged |
| Q7 | Upstream hotkey rules | **Removed** (no ctrl+alt+s, no pinned rules) |
| Q8 | What stays from upstream | Tray icon + one slim settings window. Drop hotkeys, profiles, CLI, Squirrel updater, UWP/Store packaging, installer |
| Q9 | Build/test | GitHub Actions builds the exe on `windows-latest`; the user tests on their Windows PC |
| Q10 | Repo | **Private** GitHub repo; this folder (`tilories`) with upstream history imported; MIT license and credit kept |
| Q11 | Runtime | Modern .NET: **.NET 10 LTS** (see note) |
| Q12 | Shipping | Framework-dependent single-file exe (user installs the .NET Desktop Runtime once) |

> Note on Q11: the grill offered ".NET 8", but .NET 8 support ended on 2026-11-10. .NET 10 is the current LTS, with the same trade-offs, so the plan uses `net10.0-windows`. Runtime install: `winget install Microsoft.DotNet.DesktopRuntime.10`.

Defaults the user accepted without objecting:
- Minimizing never saves. A maximized window reopens maximized on its saved monitor.
- Restore waits briefly (default 250 ms; adjustable per app) after a window first appears, so the app's own positioning doesn't overwrite ours.
- Storage is one JSON file. Portable mode (file next to the exe) is used if that file exists; otherwise `%APPDATA%\Tilories\tilories.json`. This is upstream's existing logic.

Implementation refinements (they follow from the decisions; flagged so nobody is surprised):
- **Keyboard snaps** (win+arrow, Snap Layouts) don't trigger `EVENT_SYSTEM_MOVESIZEEND`. To cover them, a location change on a top-level window also triggers a save, debounced to 500 ms per window. That still counts as "the move finished" (Q4).
- **Startup grace period:** for 2 s after a window first appears (and after we restore it), its location changes are not saved. Otherwise an app's own startup positioning would overwrite the saved spot.
- **Restore once per window handle:** windows that hide and re-show (e.g. minimize-to-tray apps) are not moved again. The handle is forgotten on `EVENT_OBJECT_DESTROY`.
- **One event mechanism:** upstream's UIAutomation `WindowOpenedEvent` is replaced by `SetWinEventHook`, which we need for saving anyway. UIAutomation is slower, misses some windows, and pulls in WPF.

## Upstream code map (what to keep/cut)

Upstream layout (`src/`):

```
WindowResizer.Common         Rect, Point, WindowPlacement, WindowState, (Shortcuts → cut)
WindowResizer.Configuration  Config, ConfigFactory, WindowSize, Profiles (→ replaced by Tilories.Logic store)
WindowResizer.Core           WindowControl/Resizer.cs (Win32: GetPlacement/SetPlacement, DPI-aware), Dpi/, Theme/,
                             WindowControl/WindowEventHandler.cs (UIAutomation → replaced), Shortcuts/ (→ cut)
WindowResizer.Base           WindowUtils.cs: ResizeWindow / UpdateOrSaveWindowSize / title matching (→ replaced)
WindowResizer.CLI            → cut
WindowResizer                WinForms app: TrayContext.cs, SettingForm + Pages (Hotkeys/Processes/Profiles/About),
                             SquirrelUpdater.cs, Utils/SystemStartup.cs (HKCU Run key, keep), Utils/Toast.cs (→ cut)
installer/, packaging/       → cut
.github/workflows/WindowResizer.yml  (msbuild + Squirrel on tag) → replaced
```

Useful pieces to reuse as-is:
- `Resizer.GetPlacement` / `Resizer.SetPlacement`: wrap `Get/SetWindowPlacement`, handle DPI awareness per window and the case where the window is on a different monitor.
- `Resizer.GetRealProcess`: resolves UWP `ApplicationFrameHost` windows to the real process.
- `Resizer.IsChildWindow`, `Resizer.IsInvisibleProcess`, `Resizer.IsForegroundFullScreen`.
- `WindowUtils.IsProcessAvailable` / `TryGetProcessName`: `MainModule.ModuleName`; throws for elevated processes, so treat a throw as "skip".
- `Utils/SystemStartup.cs`: start with Windows via the HKCU Run key.

The library projects already multi-target `net6.0-windows`, so moving to .NET 10 is mostly a TFM change. The app project is `net47` with packages that don't work on modern .NET (`squirrel.windows`, `DesktopBridge.Helpers`), and those get cut anyway.

## Target architecture

```mermaid
flowchart LR
  subgraph Win32
    H[SetWinEventHook<br/>OUTOFCONTEXT on UI thread]
  end
  H -->|SHOW / DESTROY / MOVESIZEEND /<br/>MINIMIZEEND / LOCATIONCHANGE| W[WindowWatcher<br/>Tilories.Core]
  W -->|WindowInfo DTO| F[IgnoreRules<br/>Tilories.Logic]
  W -->|first SHOW + delay| R[Restore: store.Get(proc)<br/>→ MonitorFit.Clamp → Resizer.SetPlacement]
  W -->|move end / state change,<br/>debounced, outside grace| S[Save: Resizer.GetPlacement<br/>→ store.Put(proc)]
  R & S --> ST[(PlacementStore<br/>Tilories.Logic<br/>debounced atomic JSON)]
  T[Tray + Settings UI<br/>Tilories app] --> ST
  T -->|pause| W
```

Projects after the fork:

```
src/
  Tilories.Logic/        net10.0 (no Windows APIs; tests run on macOS too)
    PlacementStore, SavedPlacement, IgnoreRules, WindowInfo, MonitorFit, Debouncer
  Tilories.Logic.Tests/  net10.0 xUnit
  Tilories.Core/         net10.0-windows  (from WindowResizer.Core + Common; Win32 + WindowWatcher)
  Tilories/              net10.0-windows WinForms exe (tray, settings)
```

### Data model (`tilories.json`)

```json
{
  "version": 1,
  "paused": false,
  "defaultRestoreDelayMs": 250,
  "ignoredProcesses": ["someapp.exe"],
  "apps": {
    "chrome.exe": {
      "rect": { "left": 100, "top": 80, "right": 1500, "bottom": 1000 },
      "state": "Normal",            // Normal | Maximized
      "maximizedPosition": { "x": 0, "y": 0 },
      "restoreDelayMs": null,       // null → defaultRestoreDelayMs
      "updatedAt": "2026-11-27T10:00:00Z"
    }
  }
}
```

- Keys are lowercase process file names (`MainModule.ModuleName`, lowercased).
- `rect` is the `WINDOWPLACEMENT.rcNormalPosition` that `Resizer.GetPlacement` returns. Workspace coordinates; store and replay them as-is.
- Writes are debounced (1 s) and atomic: write to `tilories.json.tmp`, then `File.Replace`/`File.Move(overwrite)`.
- Use `System.Text.Json` (drop Newtonsoft).

### Built-in ignore rules (`IgnoreRules`, pure function over `WindowInfo`)

Skip a window if any of these is true:
- it's a child window (`WS_CHILD`), or has an owner (`GetWindow(GW_OWNER) != 0`). This covers most dialogs.
- it has `WS_EX_TOOLWINDOW`, or `WS_EX_NOACTIVATE`
- it has no `WS_CAPTION` (popups, splash screens, menus, tooltips)
- it's cloaked (`DwmGetWindowAttribute(DWMWA_CLOAKED) != 0`; hidden UWP or virtual-desktop windows)
- its class is a shell window: `Shell_TrayWnd`, `Shell_SecondaryTrayWnd`, `Progman`, `WorkerW`, `Windows.UI.Core.CoreWindow`, `XamlExplorerHostIslandWindow`, `ForegroundStaging`
- the process is Tilories itself, the process name can't be read (elevated), or it's in `ignoredProcesses`
- `Resizer.IsInvisibleProcess(name)` is true
- the window is full-screen (`Resizer.IsForegroundFullScreen`-style check against its monitor). Don't save, don't restore.

`WindowInfo` is a plain record (hwnd as `long`, style, exStyle, className, hasOwner, isCloaked, processName, isFullScreen) so the rules can be unit-tested without Windows.

### Monitor fallback (`MonitorFit.Clamp`, pure)

Input: the saved rect, plus the work areas of the connected monitors (`Screen.AllScreens[i].WorkingArea`, passed in as plain rects).
1. If the saved rect overlaps any work area by at least 50% of its own area → return it unchanged.
2. Otherwise pick the work area nearest to the rect's center (falling back to the primary). Shrink width/height to fit inside it, then move the rect so it is fully inside, keeping its relative position where possible.
3. Never modify the stored value; only the applied rect changes (Q6).

`SetWindowPlacement` does something similar on its own when a window is fully off-screen, but it doesn't guarantee the size fits. Clamp first so the result is predictable.

## Tickets

```mermaid
flowchart LR
  T1[T1 Import + private repo] --> T2[T2 Strip, rename, .NET 10, CI]
  T1 --> T3[T3 Tilories.Logic + tests]
  T2 --> T4[T4 WindowWatcher: auto save/restore]
  T3 --> T4
  T2 --> T5[T5 Tray + settings UI]
  T3 --> T5
  T4 --> T6[T6 Manual test pass on Windows]
  T5 --> T6
```

T2 and T3 can run in parallel after T1. So can T4 and T5 after T2+T3: T5 only needs the `PlacementStore` API from T3 and a `Paused` flag on the watcher; define it as an interface in T3 so T5 doesn't wait on T4.

Notes for every ticket:
- Work on a branch and open a PR against `main` in the private repo; CI must be green.
- macOS dev box: build with `dotnet build -p:EnableWindowsTargeting=true`. Only `Tilories.Logic.Tests` can *run* on macOS. Only .NET 10 SDK is installed there, which is fine.
- Never prefix shell commands with `cd <dir>;`. Set a short `description` on every Bash call.

---

### T1: Import upstream into a private repo

**Do**
1. In `/Users/chu/src/tilories` (empty repo, branch `main`, no commits except possibly this plan doc): `git remote add upstream https://github.com/caoyue/WindowResizer.git`, fetch, merge upstream's default branch into `main` (`--allow-unrelated-histories` if this doc was already committed). This keeps full history for MIT attribution.
2. `gh repo create tilories --private --source . --remote origin --push`.
3. Keep `LICENSE` (MIT, caoyue). Add a line to the top of `README.md`: "Tilories is a private fork of caoyue/WindowResizer (MIT)…" with a link. Leave the rest of the README for T2 to rewrite.

**Done when:** the private repo exists with upstream history plus this plan; `git log` shows upstream commits; `upstream` remote kept.

---

### T2: Strip, rename, move to .NET 10, CI

**Do**
1. **Delete:** `src/WindowResizer.CLI`, `installer/`, `packaging/`, upstream `.github/workflows/*`, `SquirrelUpdater.cs`, `Utils/Toast.cs`, hotkey code (`Common/Shortcuts`, `Core/Shortcuts`, `Configuration/HotkeysType.cs`, `Controls/KeyBindButton.cs`, `Pages/HotkeysPage.cs`), profiles (`Configuration/Profiles.cs`, `ProfileEvents.cs`, `Pages/ProfilesPage.cs`), tray Save All / Restore All / profile menu items, `App.IsRunningAsUwp` / DesktopBridge usage.
2. **Merge/rename projects:** `WindowResizer.Common` + `WindowResizer.Core` → `Tilories.Core` (net10.0-windows, `UseWindowsForms`, no WPF). App → `Tilories` (net10.0-windows WinForms exe, `PlatformTarget` x64). Rename namespaces to `Tilories.*`. Rename the solution to `Tilories.sln`. Set product name, assembly name, startup Run key value and AppData folder to `Tilories`.
3. Temporarily leave `WindowResizer.Configuration` + `WindowResizer.Base` in place (renamed `Tilories.Configuration`/`Tilories.Base`, retargeted) so the app still compiles. T4 deletes them. Alternatively stub the restore path; whatever is smallest, as long as the app compiles and launches.
4. Drop packages: `squirrel.windows`, `DesktopBridge.Helpers`, `Microsoft.Toolkit.Uwp.Notifications`, `System.Resources.Extensions` (if no longer needed). Remove `WindowsEventHandle` / UIAutomation wiring if it blocks the build without WPF; T4 replaces it.
5. Publish profile: `dotnet publish src/Tilories -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true`.
6. **CI** `.github/workflows/ci.yml`: on push and PR, run on `windows-latest`: `actions/setup-dotnet` (10.0.x), `dotnet build`, `dotnet test` (once T3 lands it picks up `Tilories.Logic.Tests` automatically via the sln), `dotnet publish` as above, upload `Tilories.exe` as an artifact. On tag `v*`: also create a GitHub release with the exe attached (`softprops/action-gh-release@v2`).
7. Rewrite `README.md`: what Tilories does, install the .NET 10 Desktop Runtime (`winget install Microsoft.DotNet.DesktopRuntime.10`), download the exe from Actions/Releases, credit upstream.

**Done when:** CI is green on `windows-latest` and produces `Tilories.exe`; `dotnet build -p:EnableWindowsTargeting=true` succeeds on macOS; no references to Squirrel/hotkeys/profiles/CLI remain (`grep -ri "hotkey\|squirrel\|profile" src` is clean except unrelated words). Manual (user): the exe launches and shows a tray icon with Settings and Exit.

---

### T3: `Tilories.Logic` + tests (pure, cross-platform)

**Do** (new projects, no Windows APIs, target `net10.0`):
1. `SavedPlacement` record: `Rect` (L,T,R,B ints), `State` (Normal|Maximized), `MaximizedPosition`, `RestoreDelayMs?`, `UpdatedAt`. Define its own `Rect`/`Point` structs here; `Tilories.Core` maps to/from Win32 types.
2. `PlacementStore` (+ `IPlacementStore` interface for UI and watcher): `TryGet(process)`, `Put(process, placement)` (keeps an existing `RestoreDelayMs`), `Remove(process)`, `Ignore(process)` / `Unignore`, `IsIgnored`, `Paused` get/set, `DefaultRestoreDelayMs`, `Changed` event, `Load(path)`, debounced atomic `Save` (1 s; `FlushAsync()` for exit). Process keys are case-insensitive (store them lowercased). Schema as in "Data model" above, `System.Text.Json`, `version: 1`. A corrupt file → back it up as `tilories.json.bad-<timestamp>` and start empty (no crash).
3. Path resolution: `PlacementStore.ResolvePath(exeDir, appDataDir)`: portable if `exeDir/tilories.json` exists, else `appDataDir/Tilories/tilories.json`.
4. `WindowInfo` record + `IgnoreRules.ShouldIgnore(WindowInfo, IPlacementStore)` implementing the "Built-in ignore rules" list (style bits as `uint` constants defined here).
5. `MonitorFit.Clamp(Rect saved, IReadOnlyList<Rect> workAreas, int primaryIndex)` per "Monitor fallback".
6. `Debouncer` keyed by `long` handle (per-window 500 ms timer, injectable clock/scheduler for tests).
7. `Tilories.Logic.Tests` (xUnit): store round-trip, case-insensitive keys, Put keeps RestoreDelayMs, corrupt-file recovery, atomic write leaves no partial file, path resolution; every ignore rule hit and miss; clamp: fully visible / 50% threshold / monitor gone → nearest / too big → shrunk / negative coordinates (monitor left of primary); debouncer coalesces bursts.
8. Add both projects to the solution.

**Done when:** `dotnet test src/Tilories.Logic.Tests` passes on macOS and in CI.

---

### T4: `WindowWatcher`: automatic save + restore

Depends on T2 (app on .NET 10, project layout) and T3 (store, rules, clamp, debouncer).

**Do**
1. `Tilories.Core/Win32/` P/Invoke for: `SetWinEventHook`, `UnhookWinEvent`, `GetWindowLongPtr` (GWL_STYLE/EXSTYLE), `GetWindow(GW_OWNER)`, `GetClassName`, `DwmGetWindowAttribute(DWMWA_CLOAKED)`, `IsWindowVisible`, `GetAncestor(GA_ROOT)`. Reuse the existing `Resizer`/`NativeMethods`. Keep the `WINEVENTPROC` delegate in a field so it isn't garbage-collected.
2. `WindowWatcher` (created on the WinForms UI thread so out-of-context hooks are delivered through its message loop; flag `WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS`). Hook these events, filtering to `idObject == OBJID_WINDOW && idChild == 0`:
   - `EVENT_OBJECT_SHOW`: if the handle wasn't seen before, isn't ignored, the watcher isn't paused, and the store has an entry for the process: mark it seen, start the grace period (2 s), wait `RestoreDelayMs ?? DefaultRestoreDelayMs` (use a WinForms `Timer` / `Task.Delay` and marshal back to the UI thread; never `Thread.Sleep` on the UI thread). Then re-check that the window still exists and is visible, apply `MonitorFit.Clamp` to the saved rect using `Screen.AllScreens` work areas, and call `Resizer.SetPlacement(hwnd, rect, maxPos, state)`. Restart the grace period after applying. Every window of the process gets this, including second windows (Q5).
   - `EVENT_OBJECT_DESTROY`: forget the handle (seen set, grace period, debouncer).
   - `EVENT_SYSTEM_MOVESIZEEND`: save now (ignores the grace period, since the user did it).
   - `EVENT_SYSTEM_MINIMIZEEND` and `EVENT_OBJECT_LOCATIONCHANGE`: if not in the grace period, debounce 500 ms per handle, then save.
   - **Save** = `Resizer.GetPlacement(hwnd)`. If the state is Minimized, do nothing. Else `store.Put(process, …)`. Skip if ignored, paused, or full-screen.
3. Process name: reuse `Resizer.GetRealProcess` + `MainModule.ModuleName` (lowercased). Cache by PID for the session; on exception (elevated), cache "unreadable" and ignore.
4. Delete the old `WindowEventHandler` (UIAutomation), `Tilories.Configuration` and `Tilories.Base` (title matching, `WindowSize`, `Config`), and switch the app to `PlacementStore`. Wire it in `TrayContext`: load the store, create the watcher, and on Exit `FlushAsync()` + `Dispose()` (unhook).
5. Logging: keep upstream `Utils/Log.cs`. Log restore/save decisions at debug level behind a `"debugLog": true` key in the JSON, so the user can send logs when an app misbehaves.

**Done when:** CI is green. Manual (user, Windows):
- Open Notepad, move/resize it, close it, reopen → same spot.
- Win+left snap, close, reopen → snapped spot.
- Maximize on monitor 2, close, reopen → maximized on monitor 2.
- Minimize then close → reopens at the last normal spot (not minimized).
- Two Chrome windows → both open at the saved spot.
- Unplug monitor 2, open an app saved there → on monitor 1, fully visible. Re-plug → back on monitor 2.
- File/Save As dialogs and right-click menus are never moved or saved.

---

### T5: Tray menu + slim settings window

Depends on T2 (app shell) and T3 (`IPlacementStore`, `Paused`). Can run in parallel with T4.

**Do**
1. **Tray menu** (rebuild upstream's `BuildContextMenu`):
   - **Pause** (checkable; sets `store.Paused`, persisted). The tray tooltip shows "Tilories (paused)" when paused.
   - **Ignore an app…** opens the settings window on the Ignore list (from the tray the foreground window is the tray itself, so no "ignore current window" item).
   - **Settings**, **Start with Windows** (checkable; `SystemStartup` Add/Remove, value name `Tilories`), **Exit**.
   - Double-clicking the tray icon opens Settings.
2. **Settings window**: replace `SettingForm` pages with two tabs (keep upstream theming/`ThemeDetect` if cheap; otherwise plain WinForms):
   - **Saved apps**: grid with columns Process, Position (L,T), Size (W×H), State, Restore delay (ms, editable, blank = default), Last updated. Buttons: Forget (remove the entry), Ignore (remove + add to the ignore list). Refreshes on `store.Changed` (marshal to the UI thread).
   - **Ignored apps**: list + text box to add a process name (normalized: lowercased, `.exe` appended if missing) + Remove button. Also lists the built-in rules as read-only text so the user knows why dialogs aren't tracked.
   - Footer: Default restore delay (ms), path of the JSON file with an "Open folder" link, version + "Fork of caoyue/WindowResizer (MIT)".
3. Delete leftover upstream pages (`ProcessesPage`, `AboutPage` merged into the footer) and dead resources/icons.

**Done when:** CI is green. Manual (user): every menu item works; editing a delay and then reopening that app uses the new delay; Forget → the app opens at the Windows default spot again; Ignore → the app is no longer moved or saved; Start with Windows survives a reboot.

---

### T6: Manual acceptance pass (user, Windows PC)

No code. The user runs the T4 and T5 checklists on the CI artifact from `main`, plus:
- Run normally for a day with the usual apps; note any app that jumps or fights. Report those with `debugLog` output; fixes become follow-up tickets (usually: add to the built-in ignore list, or raise that app's restore delay).
- Tag `v0.1.0` when happy → CI attaches the exe to a release.

## Out of scope

- Per-monitor-setup layouts (Q6 alternative), per-title/per-window-class identity (Q3), saving on close (Q4), pinned/manual rules (Q7).
- Installer, auto-update, Store packaging, code signing.
- Pulling future upstream changes (the fork diverges heavily; cherry-pick `Resizer.cs` fixes by hand if ever needed).
