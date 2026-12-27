<p align="center">
  <img src="src/Audriva/Audriva.ico" width="96" height="96" alt="Audriva Icon" />
</p>

<h1 align="center">Audriva</h1>

<p align="center">
  <strong>Bluetooth audio relay for Windows 10/11</strong><br />
  Stream audio from your paired phone to your PC and hear it alongside games, calls, and desktop apps — zero virtual drivers, zero telemetry, minimal idle footprint.
</p>

<p align="center">
  <img alt="Version" src="https://img.shields.io/badge/version-0.4.0-58a6ff" />
  <img alt="Platform" src="https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-0078d4" />
  <img alt="Framework" src="https://img.shields.io/badge/.NET-10%20Desktop-512bd4" />
  <img alt="License" src="https://img.shields.io/badge/license-MIT-3fb950" />
</p>

---

## Overview

**Audriva** uses Windows' native `AudioPlaybackConnection` API to receive Bluetooth (A2DP) audio from a paired smartphone and mix it seamlessly with normal PC audio through your default playback device (speakers, headset, or wireless earbuds).

Built to stay small, predictable, and out of your way:
- **Zero virtual audio drivers**, no administrator privileges, no background services, and **zero NuGet dependencies**.
- **Zero telemetry, no network access, and no diagnostic log files.**
- **Light mode** keeps the clean, native Windows Forms look.
- **Dark mode** renders a procedural deep-universe header sky that **pauses timers and releases its cached bitmap when hidden in the notification-area tray**.

---

## Features

| Area | Details |
| --- | --- |
| **Bluetooth Audio Relay** | Event-driven `DeviceWatcher` discovery, safe `AudioPlaybackConnection` lifecycle with 8-second open confirmation, row hit-tested double-click/`Enter` connect, remembered last device, opt-in launch auto-connect, and bounded cancellable auto-reconnect (up to 5 attempts). |
| **Per-Session Volume** | Uses Core Audio (`ISimpleAudioVolume`) strictly on Audriva-owned sessions with a custom flat slider (`FlatVolumeSlider`) and muted dimming — excludes mixed-process sessions and never touches endpoint master volume or other apps. |
| **Studio Controls & Tray** | Optical Windows 11 `Segoe UI Variable` fonts, crisp `6px` status dot (gentle amber pulse while connecting only), flat owner-drawn `Audio devices` list with empty state, hairline footer rule, hover-only `Audio settings` link, tray quick-connect, `Auto-connect on launch`, live `Start with Windows` toggle, and a tray headset menu (battery, ANC modes, `Open Audriva Eclipse`) fed by Audriva Eclipse over the local `Audriva.Eclipse.Ipc` pipe. |
| **Deep-Universe Dark Mode** | Seamless 55%-height procedural sky (`#05070C` → `#1E1E1E`), 420 deterministic stars, 3 balanced constellations (`Cass`, `Cygnus`, `Sagitta`), and subtle deep-space phenomena with readability masking behind text and controls. |
| **Sun ↔ Saturn Theme Toggle** | 220 ms smoothstep atomic bitmap crossfade (`ThemeCrossfadeOverlay`) with live sky gradient interpolation and synced Windows 11 DWM title-bar caption/text colors. Rapid toggles reverse smoothly mid-flight. |
| **Rare Celestial Events** | Dark mode & visible window only (0% timer CPU when idle, suspended in tray): Shooting Star (60%), Meteor Shower (28%), UFO Flyby (9%), and the ultra-rare Audriva mascot (3%). |
| **Native Windows Integration** | Single-instance mutex (`Local\Audriva`) activates the existing window on repeat launch. Per-user installer registers Start Menu (`AppUserModelID: Audriva.Audriva`), **Settings → Apps → Installed apps**, `Win+R → Audriva`, and `Applications\Audriva.exe` friendly name. |

---

## System Requirements

- **OS:** Windows 11 recommended (Windows 10 version 2004 / build 19041 or newer supported)
- **Runtime:** [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0)
- **SDK (building from source):** .NET 10 SDK (x64)
- **Hardware:** Bluetooth adapter and driver supporting A2DP sink/receiver audio alongside your output device

---

## Installation (Per-User, No Admin Required)

From the `Audriva` repository root in PowerShell:

```powershell
Set-ExecutionPolicy -Scope Process Bypass -Force
.\Install-Audriva.ps1
```

Optional switches:

```powershell
# Add a Desktop shortcut and/or launch automatically when signing in
.\Install-Audriva.ps1 -DesktopShortcut
.\Install-Audriva.ps1 -StartWithWindows
```

After installation:
- **Start Menu / Search:** Press `Win` and search **Audriva**
- **Run dialog:** Press `Win + R` and type `Audriva`
- **Apps list:** **Settings → Apps → Installed apps → Audriva**
- **Uninstall:** Uninstall from Windows Settings, or run `.\Uninstall-Audriva.ps1` (add `-RemoveSettings` to also delete `HKCU\Software\Audriva`)

---

## Usage

1. Set your headphones or speakers as the **Windows default playback output**.
2. Pair your phone in **Settings → Bluetooth & devices**.
3. Open **Audriva**.
4. Select your device in **Audio devices** and click **Connect** (or press `Enter` / double-click its row).
5. Play media on your phone — it mixes automatically with PC/game audio.
6. **Keyboard shortcuts:** `Enter` to connect, `F5` / `Ctrl+R` to scan, `Ctrl+M` to toggle mute.
7. **Minimize** keeps Audriva on the taskbar. **Close (`×`)** hides it to the tray (`Hidden in the tray.`) and pauses all visual timers/caches. Right-click the tray icon to quick-connect, disconnect, toggle **Auto-connect on launch** or **Start with Windows**, or quit. When **Audriva Eclipse** is running with a headset connected, the same menu shows the headset name and battery, an ANC mode submenu (Off, Transparency, ANC Light / Medium / Deep / Smart), and **Open Audriva Eclipse**.

### Phone Volume Limitation

`AudioPlaybackConnection` does not expose a direct per-connection volume property. Audriva inspects Core Audio sessions on the default render endpoint and adjusts only sessions owned by the Audriva process. If Windows routes the incoming Bluetooth stream through a system-owned or mixed-process session instead, the volume slider and Mute button **remain disabled** with an explanatory tooltip rather than modifying your headset's master volume.

---

## Troubleshooting

| Symptom | What to try |
| --- | --- |
| Phone does not appear in the list | Verify the phone is paired in Windows Bluetooth settings, then click **Scan**. |
| Connection times out or stays closed | Check your phone's Bluetooth settings to ensure media audio routing is enabled, then disconnect and reconnect. |
| Volume slider and Mute are disabled | Windows did not expose a separate Audriva-owned Core Audio session for this stream. Adjust volume on your phone or use **Audio settings**. |
| Installer says Audriva is already running | Right-click the Audriva tray icon → **Quit**, then rerun `.\Install-Audriva.ps1`. |
| Launch fails asking for .NET | Install the **.NET 10 Desktop Runtime (x64)** from Microsoft. |

---

## Building & Verification

```powershell
# Build & publish single-file framework-dependent x64 executable + SHA-256 -> artifacts\win-x64\
.\Build-Release.ps1

# Or open Audriva.sln in Visual Studio / run dotnet build directly
dotnet build Audriva.sln -c Release

# Run all quality checks: 80 static checks + IPC unit tests (add -Build to publish too)
.\Test-Quality.ps1
.\Test-Quality.ps1 -Build

# IPC message tests only (private test pipe, no hardware, no running Eclipse needed)
dotnet run --project tests\Audriva.Tests -c Release

# Optional cross-platform Python static QA (requires Python 3.9+)
python .\Test-StaticQuality.py
```

---

## Project Structure

```text
Audriva/
├── Audriva.sln                         # Standard .NET solution file
├── src/Audriva/                        # Main .NET 10 WinForms project
│   ├── Audriva.csproj                  # Single-file x64 project configuration
│   ├── Audriva.ico                     # Multi-resolution application icon
│   ├── app.manifest                    # Standard asInvoker manifest
│   ├── Program.cs                      # Single-instance mutex, DPI & error guards
│   ├── MainForm.cs                     # UI layout, Bluetooth, tray & theme state
│   ├── BluetoothSource.cs              # Device list item record
│   ├── AudioSessionVolumeController.cs # Flat-vtable Core Audio session volume
│   ├── NotificationIdentity.cs         # Explicit AppUserModelID registration
│   ├── PlanetToggle.cs                 # Sun <-> Saturn morphing toggle
│   ├── ConstellationHeaderRenderer.cs  # Procedural deep-universe renderer
│   ├── ConstellationHeaderPanel.cs     # Header, body, buffered & crossfade panels
│   ├── CelestialEventController.cs     # Rare celestial events & mascot Easter egg
│   └── StudioControls.cs               # Variable fonts, flat slider, status dot & list box
├── tests/Audriva.Tests/                # IPC message tests for the Eclipse bridge client
├── docs/
│   ├── ARCHITECTURE.md                 # System design & Windows integration map
│   └── QA-CHECKLIST.md                 # Manual & hardware release checklist
├── Build-Release.ps1                   # Single-file x64 publish script
├── Install-Audriva.ps1                 # Per-user Windows installer & registrar
├── Uninstall-Audriva.ps1               # Clean Windows uninstaller
├── Test-Quality.ps1                    # 80-check PowerShell static QA suite
├── Test-StaticQuality.py               # Cross-platform Python static QA suite
├── .editorconfig                       # C# formatting & style rules
├── .gitignore                          # Git ignore rules
├── CHANGELOG.md                        # Version history & release notes
├── CONTRIBUTING.md                     # Contributor & verification guidelines
├── SECURITY.md                         # Security model & reporting policy
├── LICENSE.txt                         # MIT License
└── README.md                           # This file
```

---

## Privacy & Security

- **Local only:** Stores only user preferences under `HKCU\Software\Audriva` (`DarkMode`, `LastDeviceId`, `AutoConnect`) and optionally `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\Audriva` when **Start with Windows** is enabled. No audio or usage data leaves your machine.
- **No elevated permissions:** Runs strictly as `asInvoker`.
- **Single-instance safety:** Uses `Local\Audriva` mutex and activates the running window on duplicate launches.
- **Zero third-party dependencies:** Built solely on .NET 10, WinForms, WinRT Bluetooth APIs, and documented Win32/COM interfaces.

See [SECURITY.md](SECURITY.md) for details and vulnerability reporting.

---

## Notice & License

- **Working Name Notice:** **Audriva** is a selected working name and has **not undergone formal trademark clearance**. Verify relevant trademark registers before commercial distribution.
- **License:** [MIT License](LICENSE.txt) — Copyright © 2026 Audriva contributors.
