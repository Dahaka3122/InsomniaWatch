<p align="center">
  <img src="assets/logo.svg" alt="InsomniaWatch" width="536" />
</p>

<p align="center">
  A lightweight, open-source desktop utility for Windows 10 and Windows 11. It monitors active sleep blockers in real time, tracks wake history, and lets you manage <code>powercfg /requestsoverride</code> exceptions with a few clicks.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?style=flat-square&logo=windows" alt="Windows 10 and 11" />
  <img src="https://img.shields.io/badge/.NET-10-512BD4?style=flat-square&logo=dotnet" alt=".NET 10" />
  <img src="https://img.shields.io/badge/UI-WinForms-1E293B?style=flat-square" alt="WinForms" />
  <img src="https://img.shields.io/badge/Dependencies-Zero-10B981?style=flat-square" alt="Zero Dependencies" />
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-F59E0B?style=flat-square" alt="MIT License" /></a>
</p>

## Preview

<p align="center">
  <img src="assets/screenshot-main.png" alt="InsomniaWatch active sleep blockers view" width="960" />
</p>

<p align="center">
  <em>Live monitoring of active sleep blockers across <code>DISPLAY</code>, <code>SYSTEM</code>, <code>EXECUTION</code>, and <code>AWAYMODE</code> categories, covering processes, drivers, and Windows services alongside configured override flags.</em>
</p>

## Features

- **Live sleep blocker monitor (`powercfg /requests`)**: Displays active `DISPLAY`, `SYSTEM`, `EXECUTION`, and `AWAYMODE` power requests in real time with caller type, process or device name, reason details, active override status, and an optional raw command output panel.
- **Low-overhead system tray integration**: Runs quietly in the notification area without cluttering the taskbar. A green closed-eye icon indicates no active blockers. An amber open-eye icon warns that blockers are keeping the computer awake. A slate icon with a warning dot shows when elevation is needed to inspect `powercfg /requests`. Closing the window minimizes the app to the tray and slows down polling to minimize CPU usage.
- **Wake history (`powercfg /lastwake` and Windows Event Log)**: Combines the most recent wake source report from `powercfg /lastwake` with recent wake transitions from the Windows System event log, including `Microsoft-Windows-Power-Troubleshooter` and `Microsoft-Windows-Kernel-Power` Modern Standby wake events.
- **One-click `powercfg /requestsoverride` management**: Select an active blocker directly from the live list, pick any running desktop application, or browse for an `.exe` file on disk. Configure `DISPLAY`, `SYSTEM`, and `AWAYMODE` override flags with a live command preview and built-in validation.
- **Autostart and permanent administrator mode**: Provides a sign-in startup toggle and a permanent elevation switch directly in the main window and context menu. When both options are enabled, InsomniaWatch registers an elevated Windows Task Scheduler logon task with `--minimized` so Windows does not skip startup at sign-in.
- **Bilingual interface (English and Polish) and categorized menu**: Switch between English and Polish live without restarting the application. Both the **Options** button and the tray context menu group actions cleanly into **System & Permissions** and **Application & View**, including polling interval presets and language selection.
- **Lightweight native architecture**: Built with .NET 10 and WinForms with native Windows Dark and Light theme support, zero third-party NuGet dependencies in the application and core library, and no embedded WebView2 or Electron runtime.

## Requirements & Building

Windows 10 or Windows 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/) are required.

```powershell
dotnet build InsomniaWatch.sln -c Release
dotnet test InsomniaWatch.sln -c Release
```

To run the application directly from source:

```powershell
dotnet run --project src/InsomniaWatch/InsomniaWatch.csproj -c Release
```

To publish an executable package for 64-bit Windows:

```powershell
dotnet publish src/InsomniaWatch/InsomniaWatch.csproj -c Release -r win-x64 --self-contained false
```

InsomniaWatch supports an optional `--minimized` command-line argument to launch directly into the system tray.

## Administrator Privileges (UAC)

Querying `powercfg /requests` requires administrator privileges on Windows. Querying `powercfg /lastwake`, listing configured `powercfg /requestsoverride` rules, and reading the Windows Event Log work under a standard user account.

Because of this distinction, the application manifest uses `asInvoker` instead of forcing UAC prompts on every launch. When started without administrator rights, you can inspect wake history and active overrides right away, or click **Run as admin now** to relaunch with full live monitoring. Adding or removing an override from a standard session triggers a one-time UAC prompt only for `powercfg.exe`.

Clicking **Always as administrator** (or selecting **Always run as administrator** in the context menu) writes the `RUNASADMIN` compatibility flag for the executable under `HKCU\Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers`. If autostart is enabled at the same time, InsomniaWatch automatically migrates the startup entry from `HKCU\...\Run` to a `HighestAvailable` Windows Task Scheduler logon task with `--minimized` so elevated startup works reliably.

## Project Structure

- `src/InsomniaWatch.Core`: Domain models, English and Polish `powercfg` output parsers, XML wake event log parser, validated override command builder, localization tables, and startup integration helpers.
- `src/InsomniaWatch`: Native WinForms desktop application with system tray icons, adaptive live polling, Windows Event Log reader, and UAC/autostart management.
- `tests/InsomniaWatch.Tests`: xUnit unit test suite covering parsers, command validation, localization completeness, and startup helper generation.
- `assets`: Vector logo banner and application screenshot used in repository documentation.

## License

This project is licensed under the [MIT License](LICENSE). The MIT License is a permissive open-source license well suited for lightweight Windows utilities, allowing free personal, enterprise, and derivative use with minimal restrictions.
