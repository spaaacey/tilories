# Tilories

Tilories is a Windows tray app that remembers where every app's window was last placed and puts it back there when the app opens again.

It is a private fork of [caoyue/WindowResizer](https://github.com/caoyue/WindowResizer) (MIT). Upstream's hotkeys, profiles, CLI, updater and packaging have been removed; see [docs/tilories-plan.md](docs/tilories-plan.md) for the design and roadmap.

> Status: early. The app shell (tray icon with Settings and Exit) builds and runs; automatic save/restore is still being built.

## Install

1. Install the .NET 10 Desktop Runtime once:

   ```
   winget install Microsoft.DotNet.DesktopRuntime.10
   ```

2. Download `Tilories.exe` from the latest successful run on the [Actions](../../actions) tab (artifact `Tilories`), or from [Releases](../../releases) for tagged versions.
3. Run it. A tray icon appears.

Requires Windows 10+ (x64).

## Build

```
dotnet build Tilories.sln
dotnet publish src/Tilories -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true
```

On macOS/Linux add `-p:EnableWindowsTargeting=true` (build only; the app runs on Windows).

## Credits

Based on [WindowResizer](https://github.com/caoyue/WindowResizer) by caoyue, MIT licensed. See [LICENSE](LICENSE).
