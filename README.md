<p align="center">
  <img src="src/Audriva/Audriva.ico" width="96" height="96" alt="Audriva Icon" />
</p>

<h1 align="center">Audriva</h1>

<p align="center">
  <strong>Bluetooth audio relay for Windows 10/11</strong><br />
  Stream audio from your paired phone to your PC and hear it alongside games, calls, and desktop apps — zero virtual drivers, zero telemetry, minimal idle footprint.
</p>

<p align="center">
  <a href="https://github.com/6sEvEn-420/Audriva/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/6sEvEn-420/Audriva/actions/workflows/ci.yml/badge.svg?branch=main" /></a>
  <img alt="Version" src="https://img.shields.io/badge/version-0.5.1-58a6ff" />
  <img alt="Platform" src="https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-0078d4" />
  <img alt="Framework" src="https://img.shields.io/badge/.NET-10%20Desktop-512bd4" />
  <img alt="License" src="https://img.shields.io/badge/license-MIT-3fb950" />
  <img alt="Dependencies" src="https://img.shields.io/badge/NuGet-0%20packages-brightgreen" />
</p>

<p align="center">
  <img src="docs/images/audriva-dark.png" width="49%" alt="Audriva in dark mode" />
  <img src="docs/images/audriva-light.png" width="49%" alt="Audriva in light mode" />
</p>

<p align="center"><sub>Dark mode with the deep-universe sky and Saturn toggle on the left; light mode with the Sun toggle on the right.</sub></p>

---

## Contents

- [Overview](#overview)
- [Features](#features)
- [System requirements](#system-requirements)
- [Download and install](#download-and-install)
- [Hardware compatibility](#hardware-compatibility)
- [Usage](#usage)
- [Troubleshooting](#troubleshooting)
- [FAQ](#faq)
- [Building and verification](#building-and-verification)
- [Project structure](#project-structure)
- [Privacy and security](#privacy-and-security)
- [Contributing](#contributing)
- [Notice and license](#notice-and-license)

---

## Overview

**Audriva** uses the native Windows `AudioPlaybackConnection` API to receive Bluetooth (A2DP) audio from a paired smartphone and mix it with normal PC audio on your default playback device (speakers, headset, or wireless earbuds).

<p align="center">
  <img src="docs/images/how-it-works.png" width="90%" alt="How Audriva works: phone audio goes over Bluetooth to the PC, where Audriva mixes it with PC sound and plays both on the speakers" />
</p>

<p align="center"><sub>Phone → Bluetooth → PC → speakers. Audriva mixes the phone audio with the PC's own sound.</sub></p>

Why people choose Audriva over a virtual audio cable:

| | Audriva | Typical virtual audio cable |
| --- | --- | --- |
| Extra driver install | None | Kernel audio driver |
| Administrator rights | Never | Usually required |
| Background services | None | One or more |
| Network access or telemetry | None | Often bundled |
| Settings on disk | 3 small registry values | Config files and logs |
| License | MIT | Often closed |

**0.5.1** is the current version. See [CHANGELOG.md](CHANGELOG.md) for the full history and [Releases](https://github.com/6sEvEn-420/Audriva/releases) for ready-to-run binaries.

Built to stay small, predictable, and out of your way:

- **Zero virtual audio drivers**, no administrator privileges, no background services, and **zero NuGet dependencies**.
- **Zero telemetry, no network access, and no diagnostic log files.**
- **Light mode** keeps the clean, native Windows Forms look.
- **Dark mode** renders a procedural deep-universe header sky that **pauses timers and releases its cached bitmap when hidden in the notification-area tray**.

---

## Features

| Area | Details |
| --- | --- |
| **Bluetooth Audio Relay** | Event-driven `DeviceWatcher` discovery, safe `AudioPlaybackConnection` lifecycle with an 8-second open confirmation, row hit-tested double-click / `Enter` connect, remembered last device, opt-in launch auto-connect, and bounded cancellable auto-reconnect (up to 5 attempts). |
| **Per-Session Volume** | Uses Core Audio (`ISimpleAudioVolume`) strictly on Audriva-owned sessions with a custom flat slider (`FlatVolumeSlider`) and muted dimming. Excludes mixed-process sessions and never touches endpoint master volume or other apps. |
| **Studio Controls and Tray** | Windows 11 `Segoe UI Variable` typography, crisp `6px` status dot (amber pulse only while connecting), flat owner-drawn `Audio devices` list with empty state, hairline footer rule, hover-only `Audio settings` link, tray quick-connect, `Auto-connect on launch`, live `Start with Windows` toggle, and a tray headset menu (battery, ANC modes, `Open Audriva Eclipse`) fed by the companion app over a local pipe. |
| **Deep-Universe Dark Mode** | Seamless 55%-height procedural sky (`#05070C` → `#1E1E1E`), 420 deterministic stars, 3 balanced constellations (`Cass`, `Cygnus`, `Sagitta`), and subtle deep-space phenomena with readability masking behind text and controls. |
| **Sun ↔ Saturn Theme Toggle** | 220 ms smoothstep bitmap crossfade with live sky gradient interpolation and synced Windows 11 title-bar caption and text colors. Rapid toggles reverse smoothly mid-flight. |
| **Rare Celestial Events** | Dark mode and visible window only (no timer CPU when idle, suspended in the tray): Shooting Star (60%), Meteor Shower (28%), UFO Flyby (9%), and the ultra-rare Audriva mascot (3%). |
| **Native Windows Integration** | Single-instance mutex (`Local\Audriva`) activates the existing window on repeat launch. The per-user installer registers the Start Menu entry (`AppUserModelID: Audriva.Audriva`), **Settings → Apps → Installed apps**, `Win+R → Audriva`, and the friendly name `Applications\Audriva.exe`. |

---

## System requirements

| | Requirement |
| --- | --- |
| **Operating system** | Windows 11 (recommended) or Windows 10 version 2004 (build 19041) or newer, x64 |
| **Runtime** | [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) |
| **To build from source** | [.NET 10 SDK (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) |
| **Hardware** | A Bluetooth adapter and driver that support A2DP sink (audio receiver) mode, plus an output device |
| **Phone** | Any phone paired to Windows with media audio enabled |

The app does not need administrator rights, a GPU, or an internet connection.

Your Bluetooth adapter must be able to act as an **A2DP sink** — it must be able to receive audio from the phone, not only send PC audio to a speaker. Many adapters cannot do this. See [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md) for the tested phones, adapters, and Windows builds, and for a simple way to check your own PC before you install.

---

## Hardware compatibility

| | Tested on this repository |
| --- | --- |
| **Windows** | Windows 11, build 26300 (x64) |
| **Bluetooth adapter** | MediaTek Bluetooth MT7921 (Lenovo laptop, inbox driver) |
| **Phone** | Nothing Phone (4a) Pro |

Windows 10 and most adapters and phones are **not tested yet**. The full tables, the plain-words A2DP sink requirement, a quick check for your PC, and how to report your setup are in **[docs/COMPATIBILITY.md](docs/COMPATIBILITY.md)**.

---

## Download and install

### Option A — Download a release (recommended)

1. Open [Releases](https://github.com/6sEvEn-420/Audriva/releases) and download the latest `Audriva.exe` and `Audriva.exe.sha256`. Put the files in one folder.
   Release 0.5.1 and later also include `Install-Audriva.ps1` and `Uninstall-Audriva.ps1`. Release 0.5.0 does not include them: download [Install-Audriva.ps1](Install-Audriva.ps1) and [Uninstall-Audriva.ps1](Uninstall-Audriva.ps1) from the repository root and put them in the same folder.
2. Optional but recommended — check the file hash in PowerShell:
   ```powershell
   Get-FileHash .\Audriva.exe -Algorithm SHA256
   ```
   The result must match the value in `Audriva.exe.sha256`. Letter case does not matter: `Get-FileHash` prints the hash in uppercase, and the `.sha256` file uses lowercase.
3. Install the runtime if you do not have it: [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0).
4. Register Audriva with Windows (Start Menu, `Win+R`, Installed apps) from the folder with the files:
   ```powershell
   Set-ExecutionPolicy -Scope Process Bypass -Force
   .\Install-Audriva.ps1
   ```
   The installer finds `Audriva.exe` in the same folder. To use another file, add `-SourceExe <path>`. You can also skip step 4 and just run `Audriva.exe` directly.

The installer copies files to `%LOCALAPPDATA%\Programs\Audriva` and needs no admin rights.

**SmartScreen note:** Windows may show a SmartScreen warning for `Audriva.exe` because the file is not code-signed. Click **More info**, then **Run anyway**, only if the SHA-256 hash of the file matches `Audriva.exe.sha256` from the same release.

### Option B — Build and install from source

From the repository root in PowerShell:

```powershell
Set-ExecutionPolicy -Scope Process Bypass -Force
.\Build-Release.ps1
.\Install-Audriva.ps1
```

Optional switches:

```powershell
# Add a Desktop shortcut and/or launch automatically when signing in
.\Install-Audriva.ps1 -DesktopShortcut
.\Install-Audriva.ps1 -StartWithWindows
```

After installation:

- **Start Menu / Search:** press `Win` and search **Audriva**
- **Run dialog:** press `Win + R` and type `Audriva`
- **Installed apps:** **Settings → Apps → Installed apps → Audriva**
- **Uninstall:** use Windows Settings, or run `Uninstall-Audriva.ps1` from `%LOCALAPPDATA%\Programs\Audriva` (add `-RemoveSettings` to also delete `HKCU\Software\Audriva`)

### Option C — Install with winget

The winget manifest for 0.5.1 is in [packaging/winget](packaging/winget/manifests/a/Audriva/Audriva/0.5.1). It is not in the winget community repository yet. When it is added there, install Audriva with:

```powershell
winget install Audriva.Audriva
```

The winget package is a portable install of `Audriva.exe` and lists the .NET 10 Desktop Runtime as a dependency. It does not create the Start Menu and Installed apps entries; use Option A or Option B for that.

---

## Usage

1. Set your headphones or speakers as the **Windows default playback output**.
2. Pair your phone in **Settings → Bluetooth & devices**.
3. Open **Audriva**.
4. Select your device in **Audio devices** and click **Connect** (or press `Enter` / double-click its row).
5. Play media on your phone — it mixes automatically with PC and game audio.
6. **Keyboard shortcuts:** `Enter` to connect, `F5` / `Ctrl+R` to scan, `Ctrl+M` to toggle mute, `Ctrl+T` to switch between light and dark mode.
7. **Minimize** keeps Audriva on the taskbar. **Close (`×`)** hides it to the tray (`Hidden in the tray.`) and pauses all visual timers and caches. Right-click the tray icon to quick-connect, disconnect, toggle **Auto-connect on launch** or **Start with Windows**, or quit. When **Audriva Eclipse** is running with a headset connected, the same menu shows the headset name and battery, an ANC mode submenu (Off, Transparency, ANC Light / Medium / Deep / Smart), and **Open Audriva Eclipse**.

### Phone volume limitation

`AudioPlaybackConnection` does not expose a direct per-connection volume property. Audriva inspects Core Audio sessions on the default render endpoint and adjusts only sessions owned by the Audriva process. If Windows routes the incoming Bluetooth stream through a system-owned or mixed-process session instead, the volume slider and Mute button **remain disabled** with an explanatory tooltip rather than modifying your headset's master volume.

---

## Troubleshooting

| Symptom | What to try |
| --- | --- |
| Phone does not appear in the list | Check that the phone is paired in Windows Bluetooth settings, then click **Scan**. If it still does not show, your Bluetooth adapter may not support A2DP sink — see [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md). |
| Connection times out or stays closed | Check your phone's Bluetooth settings to make sure media audio routing is on, then disconnect and reconnect. |
| Volume slider and Mute are disabled | Windows did not expose a separate Audriva-owned Core Audio session for this stream. Adjust the volume on your phone or use **Audio settings**. |
| Installer says Audriva is already running | Right-click the Audriva tray icon → **Quit**, then run `.\Install-Audriva.ps1` again. |
| Launch fails asking for .NET | Install the **.NET 10 Desktop Runtime (x64)** from Microsoft. |

Still stuck? [Open an issue](https://github.com/6sEvEn-420/Audriva/issues/new/choose) and include your Windows build, Audriva version, and phone model.

---

## FAQ

**Why does my phone not show up in the list?**
Pair the phone in **Settings → Bluetooth & devices**, turn on media audio for the phone, then click **Scan**. If the list stays empty, your Bluetooth adapter may not support A2DP sink. The quick check for your PC and the known-good setups are in [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md).

**Why does my PC need A2DP sink?**
Bluetooth audio has two sides: a source sends audio (your phone) and a sink receives it (your headphones). For Audriva, your PC must be the sink. Many Bluetooth adapters can only send PC audio to a speaker, and they cannot receive audio from a phone. This is a hardware limit; no app can fix it. See [The A2DP sink requirement in plain words](docs/COMPATIBILITY.md#the-a2dp-sink-requirement-in-plain-words).

**Why are the volume slider and Mute button disabled?**
Windows did not expose a separate audio session that belongs to Audriva. Audriva only changes its own session, so it never changes your headset's master volume. See [Phone volume limitation](#phone-volume-limitation).

**Does Audriva need admin rights, drivers, or internet?**
No. Audriva installs per user, uses no virtual audio driver, and makes no network connections. It runs as a standard user. See [Privacy and security](#privacy-and-security) and [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

**Where does Audriva store my settings?**
Only three values in the registry under `HKCU\Software\Audriva`: `DarkMode`, `LastDeviceId`, and `AutoConnect`. It writes no files and no logs. See [Privacy and security](#privacy-and-security) and [SECURITY.md](SECURITY.md).

**Why does Windows show a SmartScreen warning?**
`Audriva.exe` is not code-signed. Check the SHA-256 hash against `Audriva.exe.sha256` from the same release before you run it. See [Download and install](#download-and-install).

**Is Audriva free?**
Yes. Audriva uses the MIT License. See [Notice and license](#notice-and-license) and [LICENSE.txt](LICENSE.txt).

---

## Building and verification

Continuous integration runs on every push and pull request ([.github/workflows/ci.yml](.github/workflows/ci.yml)): it builds the solution, runs the IPC tests, runs the static quality checks, and publishes `Audriva.exe` plus `Audriva.exe.sha256` as build artifacts.

CodeQL ([.github/workflows/codeql.yml](.github/workflows/codeql.yml)) scans the C# code and the workflow files on every push to `main`, on pull requests, and weekly. Dependabot ([.github/dependabot.yml](.github/dependabot.yml)) opens weekly pull requests when a GitHub Action or a .NET dependency has a new version.

Local commands:

```powershell
# Build and publish single-file framework-dependent x64 executable + SHA-256 -> artifacts\win-x64\
.\Build-Release.ps1

# Or open Audriva.sln in Visual Studio, or run dotnet build directly
dotnet build Audriva.sln -c Release

# Run all quality checks: 80 static checks plus the 4 IPC message tests (reported as check 81)
.\Test-Quality.ps1
.\Test-Quality.ps1 -Build

# IPC message tests only (private test pipe, no hardware, no running Eclipse needed)
dotnet run --project tests\Audriva.Tests -c Release

# Optional cross-platform Python static QA (requires Python 3.9+)
python .\Test-StaticQuality.py
```

The static checks verify source structure and safety invariants. They do not replace manual hardware testing — see [docs/QA-CHECKLIST.md](docs/QA-CHECKLIST.md).

---

## Project structure

```text
Audriva/
├── .github/
│   ├── workflows/ci.yml                # CI: build, tests, static QA, publish artifact
│   ├── workflows/release.yml           # Release: publish and attach assets on a v* tag
│   ├── workflows/codeql.yml            # CodeQL: security scan of C# code and workflows
│   ├── dependabot.yml                  # Weekly update PRs for Actions and .NET dependencies
│   ├── ISSUE_TEMPLATE/                 # Bug report and feature request forms
│   └── PULL_REQUEST_TEMPLATE.md        # PR checklist
├── Audriva.sln                         # Standard .NET solution file
├── global.json                         # Pins the .NET 10 SDK for builds
├── src/Audriva/                        # Main .NET 10 WinForms project
│   ├── Audriva.csproj                  # Single-file x64 project configuration
│   ├── Audriva.ico                     # Multi-resolution application icon
│   ├── app.manifest                    # Standard asInvoker manifest
│   ├── Program.cs                      # Single-instance mutex, DPI and error guards
│   ├── MainForm.cs                     # UI layout, Bluetooth, tray and theme state
│   ├── BluetoothSource.cs              # Device list item record
│   ├── AudioSessionVolumeController.cs # Flat-vtable Core Audio session volume
│   ├── NotificationIdentity.cs         # Explicit AppUserModelID registration
│   ├── TuneBridgeClient.cs             # Local pipe client for the companion app
│   ├── PlanetToggle.cs                 # Sun <-> Saturn morphing toggle
│   ├── ConstellationHeaderRenderer.cs  # Procedural deep-universe renderer
│   ├── ConstellationHeaderPanel.cs     # Header, body, buffered and crossfade panels
│   ├── CelestialEventController.cs     # Rare celestial events and mascot Easter egg
│   └── StudioControls.cs               # Variable fonts, flat slider, status dot and list box
├── tests/Audriva.Tests/                # IPC message tests for the Eclipse bridge client
├── docs/
│   ├── ARCHITECTURE.md                 # System design and Windows integration map
│   ├── COMPATIBILITY.md                # Tested phones, adapters, Windows builds and A2DP sink guide
│   ├── QA-CHECKLIST.md                 # Manual and hardware release checklist
│   └── images/                         # Screenshots, diagrams and banner used in this README
├── Build-Release.ps1                   # Single-file x64 publish script
├── Install-Audriva.ps1                 # Per-user Windows installer and registrar
├── Uninstall-Audriva.ps1               # Clean Windows uninstaller
├── Test-Quality.ps1                    # PowerShell quality suite (static checks + IPC tests)
├── Test-StaticQuality.py               # Cross-platform Python static QA suite
├── .editorconfig                       # C# formatting and style rules
├── .gitattributes                      # Line-ending and binary file rules
├── .gitignore                          # Git ignore rules
├── CHANGELOG.md                        # Version history and release notes
├── CODE_OF_CONDUCT.md                  # Community standards
├── CONTRIBUTING.md                     # Contributor and verification guidelines
├── RELEASING.md                        # Step-by-step release runbook for maintainers
├── SECURITY.md                         # Security model and reporting policy
├── LICENSE.txt                         # MIT License
└── README.md                           # This file
```

For the internal design, see [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

---

## Privacy and security

- **Local only:** stores only user preferences under `HKCU\Software\Audriva` (`DarkMode`, `LastDeviceId`, `AutoConnect`) and, when **Start with Windows** is enabled, `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\Audriva`. No audio or usage data leaves your machine.
- **No elevated permissions:** runs strictly as `asInvoker`.
- **Single-instance safety:** uses the `Local\Audriva` mutex and activates the running window on duplicate launches.
- **Zero third-party dependencies:** built only on .NET 10, WinForms, WinRT Bluetooth APIs, and documented Win32/COM interfaces.
- **Verifiable releases:** every release ships `Audriva.exe.sha256` for hash checking.

Found a security problem? Report it privately — see [SECURITY.md](SECURITY.md).

---

## Contributing

Ideas, bug reports, and pull requests are welcome. Start with [CONTRIBUTING.md](CONTRIBUTING.md), follow the [Code of Conduct](CODE_OF_CONDUCT.md), and look for issues labelled `good first issue`.

Maintainers publish releases with the steps in [RELEASING.md](RELEASING.md).

Good first contributions:

- Report a bug with exact steps and your Windows build.
- Improve the troubleshooting table or docs.
- Test on a phone or Bluetooth adapter that is not listed yet.

---

## Notice and license

- **Working Name Notice:** **Audriva** is a selected working name and has **not undergone formal trademark clearance**. Verify relevant trademark registers before commercial distribution.
- **License:** [MIT License](LICENSE.txt) — Copyright © 2026 Audriva contributors.
