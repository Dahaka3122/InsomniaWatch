<p align="center">
  <img src="assets/logo.svg" alt="InsomniaWatch" width="536" />
</p>

<p align="center">
  Windows 10 and Windows 11 tray utility for inspecting active <code>powercfg /requests</code> sleep blockers, checking wake history, and editing <code>powercfg /requestsoverride</code> rules.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?style=flat-square&logo=windows" alt="Windows 10 and 11" />
  <img src="https://img.shields.io/badge/.NET-10-512BD4?style=flat-square&logo=dotnet" alt=".NET 10" />
  <img src="https://img.shields.io/badge/UI-WinForms-1E293B?style=flat-square" alt="WinForms" />
  <img src="https://img.shields.io/badge/Dependencies-Zero-10B981?style=flat-square" alt="Zero Dependencies" />
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-F59E0B?style=flat-square" alt="MIT License" /></a>
</p>

## Why

Figuring out why a Windows PC refused to sleep or woke up in the middle of the night usually means opening an elevated terminal for `powercfg /requests`, running `powercfg /lastwake`, checking Event Viewer for power events, and typing out `powercfg /requestsoverride` arguments by hand. InsomniaWatch wraps those commands and event log queries in a small WinForms app that stays in the system tray.

## Preview

<p align="center">
  <img src="assets/screenshot-main.png" alt="InsomniaWatch active sleep blockers view" width="960" />
</p>

<p align="center">
  <em>Active sleep blockers across <code>DISPLAY</code>, <code>SYSTEM</code>, <code>EXECUTION</code>, and <code>AWAYMODE</code> categories, together with matching override flags.</em>
</p>

## What It Does

- **Live sleep blocker view (`powercfg /requests`)**: Polls `DISPLAY`, `SYSTEM`, `EXECUTION`, and `AWAYMODE` requests and shows caller type, process or driver target, reason text, active override flags, and an optional raw command output panel.
- **System tray status and adaptive polling**: Uses a green closed-eye icon when no blockers are active, an amber open-eye icon when blockers are present, and a slate warning icon when administrator rights are needed or `powercfg` output cannot be read or parsed. Closing the window hides it to the tray and slows down polling to reduce background work.
- **Wake history (`powercfg /lastwake` and Event Log)**: Pairs the latest `powercfg /lastwake` output with recent `Microsoft-Windows-Power-Troubleshooter` and `Microsoft-Windows-Kernel-Power` Modern Standby wake entries from the Windows System event log.
- **`powercfg /requestsoverride` editor**: Lets you create or edit `DISPLAY`, `SYSTEM`, and `AWAYMODE` exceptions from an active blocker, a running process, or a selected `.exe` file, with command preview and argument validation before invoking `powercfg.exe`.
- **Autostart and permanent admin mode**: Toggles sign-in startup and permanent elevation from the window or tray menu. When both are active, InsomniaWatch registers an elevated Windows Task Scheduler logon task with `--minimized` instead of `HKCU\...\Run`, because Windows skips elevated entries in the Run registry key at sign-in.
- **English and Polish UI**: Switches between English and Polish at runtime without restarting. Built with .NET 10 and WinForms, with native Dark and Light theme support and no third-party runtime packages or embedded browser engine.

## Resource Usage

Sample measurements taken on Windows 11 Pro (AMD Ryzen 5 5600X, 12 logical threads) running the `Release` framework-dependent .NET 10 build as administrator, averaged over ~26 s windows:

| Mode | Polling Interval | RAM (Private Working Set) | Total Working Set | CPU (`InsomniaWatch.exe`) |
| --- | --- | --- | --- | --- |
| Main window open | 3 s (default) | 26.9 MB | 92.4 MB | 0.03% total (0.41% of 1 thread) |
| Hidden in system tray | 10 s (throttled) | 27.9 MB | 93.5 MB | 0.01% total (0.12% of 1 thread) |

Private Working Set corresponds to the Memory column in Windows Task Manager (`Win32_PerfRawData_PerfProc_Process.WorkingSetPrivate`). Total Working Set includes shared Windows and .NET runtime DLLs. CPU figures measure `InsomniaWatch.exe` via `Process.TotalProcessorTime`. Each poll also spawns a short-lived `powercfg.exe /requests` process (and `/requestsoverride` every 10th poll).

## Requirements & Building

Requires Windows 10 or Windows 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/).

```powershell
dotnet build InsomniaWatch.sln -c Release
dotnet test InsomniaWatch.sln -c Release
```

Run from source:

```powershell
dotnet run --project src/InsomniaWatch/InsomniaWatch.csproj -c Release
```

Publish a 64-bit Windows build:

```powershell
dotnet publish src/InsomniaWatch/InsomniaWatch.csproj -c Release -r win-x64 --self-contained false
```

Pass `--minimized` on startup to launch directly into the system tray.

## Administrator Privileges (UAC)

Windows requires administrator privileges for `powercfg /requests`. Reading `powercfg /lastwake`, listing `powercfg /requestsoverride` rules, and reading the System event log work under a standard user account.

Because of that split, the manifest uses `asInvoker` instead of prompting for UAC on every launch. Without elevation you can inspect wake history and overrides immediately, or use **Run as admin now** to relaunch elevated. Saving or deleting an override from a standard session prompts for UAC only for that single `powercfg.exe` invocation.

Enabling **Always as administrator** writes the `RUNASADMIN` compatibility flag under `HKCU\Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers` while preserving existing flags. If autostart is enabled at the same time, startup migrates automatically to a `HighestAvailable` Task Scheduler logon task with `--minimized`.

## Known Limitations

- **Locale coverage for `powercfg` parsing**: Output parsers are tested against English and Polish Windows output. If `powercfg /requests` returns an empty or unrecognized format on another display language, InsomniaWatch displays an unrecognized-output warning instead of reporting "no blockers", and you can inspect the raw output directly in the window.
- **Elevation requirement**: Live blocker monitoring depends on `powercfg /requests`, so administrator rights are required for that tab.
- **Platform**: Targets Windows 10 and Windows 11 (`win-x64`) on .NET 10 WinForms.

## Project Structure

- `src/InsomniaWatch.Core`: Domain models, English and Polish `powercfg` output parsers, XML wake event log parser, validated override command builder, localization tables, and startup integration helpers.
- `src/InsomniaWatch`: WinForms desktop app with system tray integration, adaptive polling, Event Log reader, and UAC/autostart management.
- `tests/InsomniaWatch.Tests`: xUnit test suite covering parsers, command validation, localization completeness, and startup helper generation.
- `assets`: Logo SVG and main window screenshot.

## License

MIT. See [LICENSE](LICENSE).
