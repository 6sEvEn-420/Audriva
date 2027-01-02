<p align="center">
  <img src="src/Audriva/Audriva.ico" width="96" height="96" alt="Audriva Icon" />
</p>

<h1 align="center">Audriva</h1>

<p align="center">
  <strong>Bluetooth audio relay for Windows 10/11</strong><br />
  Plays audio from your paired phone on your PC, mixed with whatever else is running.<br />
  <sub>No virtual audio driver &nbsp;·&nbsp; No admin rights &nbsp;·&nbsp; No telemetry &nbsp;·&nbsp; Zero NuGet packages</sub>
</p>

<p align="center">
  <a href="https://github.com/6sEvEn-420/Audriva/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/6sEvEn-420/Audriva/actions/workflows/ci.yml/badge.svg?branch=main" /></a>
  <img alt="Version" src="https://img.shields.io/badge/version-0.7.0-58a6ff" />
  <img alt="Platform" src="https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-0078d4" />
  <img alt="Framework" src="https://img.shields.io/badge/.NET-10%20Desktop-512bd4" />
  <img alt="License" src="https://img.shields.io/badge/license-MIT-3fb950" />
  <img alt="Dependencies" src="https://img.shields.io/badge/NuGet-0%20packages-brightgreen" />
</p>

<p align="center">
  <sub><a href="https://6seven-420.github.io/Audriva/"><strong>Website</strong></a> &nbsp;·&nbsp; Open source under MIT &nbsp;·&nbsp; <a href="https://github.com/6sEvEn-420/Audriva/issues/23">Testers wanted</a> &nbsp;·&nbsp; <a href="https://github.com/6sEvEn-420/Audriva/issues?q=is%3Aissue+is%3Aopen+label%3A%22good+first+issue%22">Good first issues</a> &nbsp;·&nbsp; <a href="ROADMAP.md">Roadmap</a> &nbsp;·&nbsp; <a href="CONTRIBUTING.md">Contributing</a></sub>
</p>

<p align="center">
  <sub><a href="https://github.com/6sEvEn-420/Audriva/releases/latest"><strong>Download the latest release</strong></a>, extract the zip, then run <code>.\Install-Audriva.ps1</code>.<br />See <a href="#download-and-install">Download and install</a> for the other options.</sub>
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
- [Testers wanted](#testers-wanted)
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

Audriva uses the Windows `AudioPlaybackConnection` API to receive Bluetooth (A2DP) audio from a paired phone and play it on your default output device, mixed with normal PC sound.

<p align="center">
  <img src="docs/images/how-it-works.png" width="100%" alt="3D overview of Audriva: phone audio flows as a glowing waveform into the Audriva app window, then out as one mixed signal to a speaker. No virtual audio driver, admin rights or telemetry." />
</p>

<p align="center"><sub>Phone audio comes in over Bluetooth A2DP, mixes with PC sound in Audriva, and plays through your speakers or headphones.</sub></p>

The usual alternative is a virtual audio cable, which needs a kernel driver and usually a background service and admin rights. Audriva uses built-in Windows APIs instead:

| | Audriva | Typical virtual audio cable |
| --- | --- | --- |
| Extra driver install | None | Kernel audio driver |
| Administrator rights | Never | Usually required |
| Background services | None | One or more |
| Network access or telemetry | None | Often bundled |
| Settings on disk | Small per-user registry values and one cached tray icon | Config files and logs |
| License | MIT | Often closed |

**0.7.0** is the latest tagged release. See [CHANGELOG.md](CHANGELOG.md) for the full history and [Releases](https://github.com/6sEvEn-420/Audriva/releases) for ready-to-run binaries. Items under **Unreleased** in the changelog are already on `main` and will be part of the next release.

A few things it does not do:

- No virtual audio drivers, admin rights, background services, or NuGet packages.
- No telemetry, no network access, and no log files.
- Light mode keeps the standard WinForms look. Dark mode draws a procedural night sky behind the header, with stars, constellations and the occasional celestial event.
- When the window is hidden to the tray or minimized, audio-session and call-quality polling pause; hiding to the tray also stops visual timers and releases the cached sky bitmap.

---

## Features

| Area | Details |
| --- | --- |
| Bluetooth relay | Event-driven `DeviceWatcher` discovery and an `AudioPlaybackConnection` lifecycle with a 12-second open deadline and state confirmation. Connect by double-clicking a row or pressing `Enter`. Remembers the last device, with opt-in auto-connect on launch and cancellable auto-reconnect (up to 5 attempts). |
| Input gain | Controls the phone's hidden "A2DP SNK" capture input level (the device Windows lists as a microphone). Slider 100% maps to 90% of the Windows capture level, leaving headroom that reduces distortion, clipping and static. By default it resets to 100% when a connection starts; the tray option **Remember input gain per phone** restores a saved level per phone instead (off by default, and turning it off deletes the saved levels). The custom flat slider (`FlatVolumeSlider`) is labelled **Input gain**, dims when muted, and exposes a UI Automation slider role with its 0-100 value. If the capture endpoint is unavailable, it falls back to adjusting the phone's Core Audio session volume (`ISimpleAudioVolume`). Output endpoint master volume and other apps are never touched. |
| Audio-quality warning | While the window is open, checks whether the Windows default output is a Bluetooth headset whose Hands-Free microphone is held open by another app (for example a dictation, voice-chat or browser app). If so, the window shows **Headset microphone in use — Bluetooth audio is in call quality** with a **How to fix** link that opens the steps in a dialog matching the current light or dark theme, including its title bar and borders. The tooltip and dialog name the actual app holding the microphone on that PC (several apps are listed when more than one holds it). Polling pauses while the window is minimized or hidden to the tray. Read-only: it never opens the microphone, changes devices or touches other apps. |
| Controls and tray | `Segoe UI Variable` on Windows 11, a 6 px status dot (pulses amber only while connecting or retrying), and a flat owner-drawn device list with an empty state. Status labels and the Mute/Unmute button have explicit screen-reader names. The tray menu follows the app theme and includes quick-connect, `Auto-connect on launch`, `Remember input gain per phone`, `Start with Windows`, and `Check for updates`. With the Audriva Eclipse companion app running, it also shows headset battery and ANC controls over a local pipe. |
| Deep-universe dark mode | A 55%-height procedural sky (`#05070C` → `#1E1E1E`), 420 stars placed deterministically, 3 constellations (`Cass`, `Cygnus`, `Sagitta`) and distant deep-space objects. Text and controls sit over a readability mask. |
| Sun ↔ Saturn toggle | 220 ms smoothstep crossfade with interpolated sky gradient and matching Windows 11 title-bar colours. Pressing it again mid-transition reverses from the current state. |
| Celestial events | Only in dark mode and only while the window is visible. Shooting Star (60%), Meteor Shower (28%), UFO Flyby (9%) and the rare Audriva mascot (3%). The animation timer runs only while an event is on screen, and events pause when the window is hidden. |
| Windows integration | Single-instance mutex (`Local\Audriva`) that activates the existing window on a second launch. The per-user installer adds Start Menu and Installed apps entries (`AppUserModelID: Audriva.Audriva`), `Win+R → Audriva`, and the friendly name `Applications\Audriva.exe`. |

---

## System requirements

| | Requirement |
| --- | --- |
| Operating system | Windows 11 (recommended) or Windows 10 version 2004 (build 19041) or newer, x64 |
| Runtime | [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) |
| To build from source | [.NET 10 SDK (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) |
| Hardware | A Bluetooth adapter and driver that support A2DP sink mode, plus an output device |
| Phone | Any phone paired to Windows with media audio enabled |

No administrator rights, GPU, or internet connection are needed.

Your Bluetooth adapter has to act as an **A2DP sink**, meaning it can receive audio from the phone, not just send PC audio to a speaker. Many adapters cannot do this. [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md) lists the phones, adapters and Windows builds tested so far, and explains how to check your PC before installing. The same check with what each result means is on the site: [A2DP sink check](https://6seven-420.github.io/Audriva/#a2dp-check).

---

## Hardware compatibility

| | Tested on this repository |
| --- | --- |
| Windows | Windows 11, build 26300 (x64) |
| Bluetooth adapter | MediaTek Bluetooth MT7921 (Lenovo laptop, inbox driver) |
| Phone | Nothing Phone (4a) Pro |

Windows 10 and most other adapters and phones have not been tested yet. See [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md) for the full tables, an explanation of the A2DP sink requirement, a quick check for your PC, and how to report your setup.

---

## Testers wanted

Audriva has only been tested on one laptop, one phone and one adapter so far. You can help even if you do not have a Bluetooth adapter:

- **Clean Windows VM install (10–15 minutes, no Bluetooth needed):** download, verify and install the release in a fresh Windows 10 or 11 VM, then check the app UI, tray, theme, `Start with Windows` and uninstall. This is the quickest way to help.
- **Feature and hardware test (needs an A2DP sink adapter and a phone):** check phone audio mixing, Input gain, Mute, reconnect and tray behaviour on your setup.

Steps for both tracks are in [docs/TESTING.md](docs/TESTING.md). Share results in [Testers wanted #23](https://github.com/6sEvEn-420/Audriva/issues/23) or with the [test report form](https://github.com/6sEvEn-420/Audriva/issues/new?template=test_report.yml). Hardware results also go to the [hardware report form](https://github.com/6sEvEn-420/Audriva/issues/new?template=hardware_report.yml). A clean pass helps as much as a failure.

---

## Download and install

### Option A — Download a release (recommended)

1. Open [Releases](https://github.com/6sEvEn-420/Audriva/releases) and download the `Audriva-<version>.zip` asset (for example `Audriva-0.7.0.zip`). Extract it into a folder. It contains `Audriva.exe`, `Install-Audriva.ps1`, `Uninstall-Audriva.ps1`, and a `.sha256` file for each. If you prefer separate downloads, the same six files are listed under the release's Assets too; put them in one folder.
2. Check the file hashes (optional, but recommended):
   ```powershell
   Get-FileHash .\Audriva.exe -Algorithm SHA256
   ```
   The result must match the value in `Audriva.exe.sha256`. Letter case does not matter: `Get-FileHash` prints the hash in uppercase, and the `.sha256` file uses lowercase. The scripts have hash files too: compare `Get-FileHash .\Install-Audriva.ps1 -Algorithm SHA256` with `Install-Audriva.ps1.sha256`, and the same for `Uninstall-Audriva.ps1`.
3. If you do not have the runtime yet, install [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0).
4. From the folder with the files, register Audriva with Windows (Start Menu, `Win+R`, Installed apps):
   ```powershell
   Set-ExecutionPolicy -Scope Process Bypass -Force
   .\Install-Audriva.ps1
   ```
   The installer finds `Audriva.exe` in the same folder. To use another file, add `-SourceExe <path>`. You can also skip this step and run `Audriva.exe` directly.

   The optional switches shown under Option B also work with the downloaded release: `.\Install-Audriva.ps1 -DesktopShortcut` adds a Desktop shortcut, and `.\Install-Audriva.ps1 -StartWithWindows` launches Audriva automatically when you sign in.

The installer copies files to `%LOCALAPPDATA%\Programs\Audriva` and needs no admin rights.

**SmartScreen note:** Windows may show a SmartScreen warning for `Audriva.exe` because the file is not code-signed. Check the hash first, then follow [If Windows shows a SmartScreen warning](#if-windows-shows-a-smartscreen-warning).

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

Audriva is listed in `winget-pkgs` as `Audriva.Audriva`: [microsoft/winget-pkgs#519988](https://github.com/microsoft/winget-pkgs/pull/519988) merged on 1 January 2027 with the 0.6.2 manifest, and winget now serves 0.6.2. Install with:

```powershell
winget install Audriva.Audriva
```

The 0.7.0 manifest lives in [packaging/winget](packaging/winget/manifests/a/Audriva/Audriva/0.7.0) and is submitted as [microsoft/winget-pkgs#524561](https://github.com/microsoft/winget-pkgs/pull/524561). Until that update merges, winget installs 0.6.2; use Option A or Option B for 0.7.0. If winget reports no package found, run `winget source update` and try again, or use Option A or Option B.

The winget package is a portable install of `Audriva.exe` and depends on the .NET 10 Desktop Runtime. It does not create Start Menu or Installed apps entries; use Option A or Option B if you want those.

### If Windows shows a SmartScreen warning

`Audriva.exe` is not code-signed, so Windows Defender SmartScreen may show a blue **Windows protected your PC** dialog on first run. It shows **Unknown publisher** for any unsigned app. Check the file before clicking **Run anyway**:

1. In PowerShell, in the folder with the downloaded files, run:
   ```powershell
   Get-FileHash .\Audriva.exe -Algorithm SHA256
   ```
2. Compare the result with the value in `Audriva.exe.sha256` from the same release. Letter case does not matter.
3. If the values do not match, delete `Audriva.exe` and download it again. Do not run the file.
4. If they match, click **More info** in the SmartScreen dialog, then **Run anyway**.

Download the files only from this repository's [Releases](https://github.com/6sEvEn-420/Audriva/releases). A copy from another site is not covered by the hash file.

If PowerShell blocks the installer script because running scripts is disabled, use the command in step 4 of [Option A](#option-a--download-a-release-recommended). It applies to that PowerShell window only and does not change a system setting.

---

## Usage

1. Set your headphones or speakers as the **Windows default playback output**.
2. Pair your phone in **Settings → Bluetooth & devices**.
3. Open **Audriva**.
4. Select your device in **Audio devices** and click **Connect** (or press `Enter` / double-click the row).
5. Play media on your phone. It mixes automatically with PC and game audio.
6. **Keyboard shortcuts:** `Enter` connects, `F5` / `Ctrl+R` rescans, `Ctrl+M` toggles mute, `Ctrl+T` switches between light and dark mode.
7. **Minimize** keeps Audriva on the taskbar and pauses audio-session and call-quality polling. **Close (`×`)** hides it to the tray (`Hidden in the tray.`) and pauses the same checks, visual timers and caches. Polling resumes when you show or restore the window.

Right-click the tray icon to quick-connect, disconnect, toggle **Auto-connect on launch** or **Start with Windows** (it starts hidden in the tray), open **Check for updates** to visit the Releases page, or quit. When the **Audriva Eclipse** companion app is running with a headset connected, the same menu shows the headset name and battery, an ANC mode submenu (Off, Transparency, ANC Light / Medium / Deep / Smart), and **Open Audriva Eclipse**.

### Phone volume limitation

`AudioPlaybackConnection` does not expose a per-connection volume property, and Windows plays the incoming audio itself rather than through Audriva's process. Windows creates a hidden capture endpoint for the phone named after its A2DP sink input, for example `Microphone (Nothing Phone (4a) Pro A2DP SNK)`, plus a render session named after it. Audriva matches that name to the connected phone and the "A2DP" marker. **Input gain** controls the capture endpoint's input level and resets to its 100% mark when a connection starts. The slider's 100% maps to 90% of the Windows capture level, leaving headroom that reduces distortion, clipping and static. The rendered phone session is kept at 100% while the capture level is in use, and Mute mutes the rendered session. If the hidden capture endpoint is not available, the slider falls back to the phone's audio session volume. If neither matches the phone name, the **Input gain** slider and Mute button **remain disabled** with a tooltip explaining why, rather than changing your headset's master volume.

---

## Troubleshooting

Start with the group that matches your symptom.

### Install and first run

| Symptom | What to try |
| --- | --- |
| Windows shows **Windows protected your PC** | The file is not code-signed. Check the SHA-256 hash, then click **More info** → **Run anyway**. See [If Windows shows a SmartScreen warning](#if-windows-shows-a-smartscreen-warning). |
| PowerShell says running scripts is disabled on this system | Run `Set-ExecutionPolicy -Scope Process Bypass -Force` in the same PowerShell window first. It applies only to that window. See step 4 of [Option A](#option-a--download-a-release-recommended). |
| Installer says Audriva is already running | Right-click the Audriva tray icon → **Quit**, then run `.\Install-Audriva.ps1` again. |
| Installer says it cannot find `Audriva.exe` | Extract the whole zip, or put `Install-Audriva.ps1` in the same folder as `Audriva.exe`. To use a file elsewhere: `.\Install-Audriva.ps1 -SourceExe C:\path\Audriva.exe`. |
| Installer says `Uninstall-Audriva.ps1` was not found | Extract the whole release zip, or put `Install-Audriva.ps1` and `Uninstall-Audriva.ps1` in the same folder. The installer stops before changing anything. |
| Launch fails asking for .NET | Install the **.NET 10 Desktop Runtime (x64)** from Microsoft. |
| `winget install Audriva.Audriva` finds no package | Run `winget source update` and try again; the package is in winget's public index as 0.6.2. Until the [0.7.0 update](https://github.com/microsoft/winget-pkgs/pull/524561) is listed, winget installs 0.6.2. See [Option C](#option-c--install-with-winget). |

### Phone does not appear or does not connect

| Symptom | What to try |
| --- | --- |
| Phone does not appear in the list | Pair the phone in **Settings → Bluetooth & devices**, turn on media audio for the phone, then click **Scan** (`F5` / `Ctrl+R`). If it still does not appear, your Bluetooth adapter may not support A2DP sink; see [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md). |
| Phone shows in Windows Bluetooth settings but not in Audriva | Remove the pairing on both the PC and the phone, pair again, then click **Scan**. If it still does not show, turn Bluetooth off and on in Windows. |
| Connection times out or stays closed | Check that media audio is on for the phone, then disconnect and reconnect. Keep the phone close to the PC. |
| Message **Disconnect the active device before switching.** | Audriva plays one phone at a time. Disconnect the current device first, then connect the other one. |
| Connection drops after sleep or when the phone goes out of range | Audriva retries up to 5 times. If it gives up, click **Connect** again. Turn on **Auto-connect on launch** if you always use the same phone. |

### Connected, but no sound or bad sound

| Symptom | What to try |
| --- | --- |
| Connected, but no sound from the PC | Check the Windows default playback device (speakers or headphones), the volume on the phone, and the volume on the PC. Click **Audio settings** in the app to open Windows Sound settings. |
| Phone audio plays on the phone, not on the PC | Set the Bluetooth audio output on the phone to the PC. On some phones, turn off media audio for other paired devices or disconnect them. |
| Sound is late or breaks up | Bluetooth audio has some delay. Move the phone closer, keep it in line of sight, and close other apps using Bluetooth audio. A busy 2.4 GHz Wi-Fi network can also cause dropouts. |
| Phone audio sounds thin, mono or like a phone call | Bluetooth headphones switch to Hands-Free (call) mode while any app uses the headset microphone, which drops all PC output to 16 kHz mono. Close or reconfigure that app (voice chat, dictation, browser), pick another microphone for it, or turn off Handsfree Telephony for the headset in Devices and Printers → the headset's Properties → Services. Reconnect the headset if the sound does not switch back. Audriva shows a warning with a **How to fix** link while this is happening. |
| Input gain slider and Mute are disabled | Windows has not listed an A2DP capture endpoint or audio session matching this phone name yet. Reconnect the phone and try again, or adjust the volume on the phone or with **Audio settings**. See [Phone volume limitation](#phone-volume-limitation). |

### App window and tray

| Symptom | What to try |
| --- | --- |
| Close (`×`) hides the window | This is intended. Audriva stays in the tray to keep the audio relay open. Double-click the tray icon, or right-click it and click **Open**, to show the window again. Use **Quit** in the tray menu to exit. |
| Audriva does not start when you sign in | Turn on **Start with Windows** in the tray menu, or run `.\Install-Audriva.ps1 -StartWithWindows` from the folder with `Audriva.exe`. At sign-in Audriva starts hidden in the tray; double-click the tray icon to show it. |
| Start Menu does not show Audriva | Run `.\Install-Audriva.ps1` again from the folder with `Audriva.exe`. A winget install is portable and does not create Start Menu entries. |
| Want to remove Audriva | Use **Settings → Apps → Installed apps → Audriva → Uninstall**, or run `Uninstall-Audriva.ps1` from `%LOCALAPPDATA%\Programs\Audriva`. Add `-RemoveSettings` to also delete `HKCU\Software\Audriva`. |

Still stuck? [Open an issue](https://github.com/6sEvEn-420/Audriva/issues/new/choose) and include your Windows build, Audriva version, and phone model.

---

## FAQ

**Can I play my phone's audio through my PC without a virtual audio cable?**
Yes, if your Bluetooth adapter supports A2DP sink. Audriva receives the phone's A2DP audio through the built-in Windows `AudioPlaybackConnection` API and plays it on your PC's default output alongside PC sound. It installs no virtual audio device and needs no admin rights. Check [System requirements](#system-requirements) and [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md) before installing.

**Can I use my phone as an audio source while gaming or streaming on my PC?**
Yes, your phone's audio mixes with PC sound on the Windows default output. Audriva handles one phone at a time, and **Input gain** controls only that phone stream. It does not create a separate input device for recording or streaming software. See [Phone volume limitation](#phone-volume-limitation).

**Why does phone audio sometimes sound thin, mono or like a phone call?**
Bluetooth headsets share one radio between stereo playback (A2DP) and their call microphone (Hands-Free). While another app holds the headset microphone open — a dictation tool, voice chat, meeting app or browser tab — Windows switches the headset to Hands-Free call mode and all PC audio, including Audriva's, drops to 16 kHz mono. The Audriva window shows **Headset microphone in use — Bluetooth audio is in call quality** with a **How to fix** link when it detects this. To restore stereo: close that app or choose another microphone in its input settings (the built-in or a USB microphone); set the built-in microphone as the default input in Windows Sound settings; or, if you only listen on the headset, turn off Handsfree Telephony for it in Devices and Printers → the headset's Properties → Services. Reconnect the headset if the sound does not return to normal.

**Is Audriva a virtual audio cable?**
No. It creates no virtual audio device or kernel driver. Windows handles the Bluetooth A2DP connection, and Audriva controls the matched phone stream through native audio interfaces. See the comparison table in [Overview](#overview).

**Why does my phone not show up in the list?**
Pair it in **Settings → Bluetooth & devices**, turn on media audio for the phone, then click **Scan**. If the list stays empty, your Bluetooth adapter may not support A2DP sink. The quick check for your PC and the known-good setups are in [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md).

**Why does my PC need A2DP sink?**
Bluetooth audio has two sides: a source sends audio (your phone) and a sink receives it (your headphones). For Audriva, your PC must be the sink. Many Bluetooth adapters can only send PC audio to a speaker and cannot receive audio from a phone. That is a hardware limit no app can work around. See [The A2DP sink requirement in plain words](docs/COMPATIBILITY.md#the-a2dp-sink-requirement-in-plain-words).

**Does Audriva run on ARM64 (Windows on ARM)?**
No. Audriva is built for x64 only. See [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md) for the supported platforms.

**Why are the Input gain slider and Mute button disabled?**
Windows has not listed an A2DP capture endpoint or audio session that matches the phone's name. Audriva only changes those when it can identify them clearly and never changes your headset's master volume. See [Phone volume limitation](#phone-volume-limitation).

**Does Audriva need admin rights, drivers, or internet?**
No. It installs per user, uses no virtual audio driver, and makes no network connections. It runs as a standard user. See [Privacy and security](#privacy-and-security) and [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

**Where does Audriva store my settings?**
Values in the registry under `HKCU\Software\Audriva`: `DarkMode`, `LastDeviceId`, `AutoConnect`, and `RememberInputGain` (off by default). While **Remember input gain per phone** is on, it also stores one percentage per phone under `HKCU\Software\Audriva\InputGainLevels`, named with a SHA-256 hash of the device id; turning the option off deletes that subkey. At each launch it also writes a cached copy of its own icon to `%LOCALAPPDATA%\Audriva\NotificationIcon.png` and registers its notification identity under `HKCU\Software\Classes\AppUserModelId\Audriva.Audriva` so notifications show the right name and icon. It writes no logs. See [Privacy and security](#privacy-and-security) and [SECURITY.md](SECURITY.md).

**Does Audriva remember my Input gain?**
Yes, if you turn on **Remember input gain per phone** in the tray menu. It is off by default, so every connection starts at 100% (90% of the Windows capture input). When enabled, the slider level is saved per phone and restored after the phone's audio stream appears; turning the option off clears the saved levels and returns to resetting to 100% on each connection. Mute is never remembered.

**Why does Windows show a SmartScreen warning?**
`Audriva.exe` is not code-signed. Check the SHA-256 hash against `Audriva.exe.sha256` from the same release before you run it. See [Download and install](#download-and-install).

**Is Audriva free?**
Yes, under the MIT License. See [Notice and license](#notice-and-license) and [LICENSE.txt](LICENSE.txt).

---

## Building and verification

Continuous integration runs on every push to `main` and every pull request ([.github/workflows/ci.yml](.github/workflows/ci.yml)). It builds the solution, runs the unit tests, static quality checks and isolated installer integration tests, and publishes `Audriva.exe`, the `.sha256` files for the exe and both scripts, and the one-download `Audriva-<version>.zip` bundle as build artifacts.

CodeQL ([.github/workflows/codeql.yml](.github/workflows/codeql.yml)) scans the C# code and workflow files on pushes to `main`, on pull requests, and weekly. Dependabot ([.github/dependabot.yml](.github/dependabot.yml)) opens weekly pull requests when a GitHub Action or a .NET dependency has a new version.

Local commands:

```powershell
# Build and publish single-file framework-dependent x64 executable + SHA-256 -> artifacts\win-x64\
.\Build-Release.ps1

# Or open Audriva.sln in Visual Studio, or run dotnet build directly
dotnet build Audriva.sln -c Release

# Run all quality checks: 99 static checks plus the unit tests (reported as check 100)
.\Test-Quality.ps1
.\Test-Quality.ps1 -Build

# Run automated install, upgrade, safety and uninstall tests (31 checks, isolated sandbox)
.\Test-Installer.ps1

# Unit tests only (Eclipse IPC, session matcher, headset call-quality matcher, Input gain mapping and memory, slider value parsing, Core Audio error mapping, timed operations; 29 tests, no hardware needed)
dotnet run --project tests\Audriva.Tests -c Release

# Optional cross-platform Python static QA (requires Python 3.9+)
python .\Test-StaticQuality.py
```

The static checks verify source structure and safety invariants. They do not replace manual hardware testing; see [docs/QA-CHECKLIST.md](docs/QA-CHECKLIST.md).

---

## Project structure

```text
Audriva/
├── .github/
│   ├── workflows/ci.yml                # CI: build, tests, static QA, publish artifact
│   ├── workflows/release.yml           # Release: publish and attach assets on a v* tag
│   ├── workflows/pages.yml             # Pages: deploy the 3D landing page from site/ on pushes to main
│   ├── workflows/codeql.yml            # CodeQL: security scan of C# code and workflows
│   ├── dependabot.yml                  # Weekly update PRs for Actions and .NET dependencies
│   ├── ISSUE_TEMPLATE/                 # Bug report, feature request, hardware report and test report forms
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
│   ├── AudioSessionVolumeController.cs # Flat-vtable Core Audio input level and session volume
│   ├── AudioComInterop.cs              # Shared Core Audio COM interfaces and safe release helper
│   ├── HeadsetCallQualityMonitor.cs    # Read-only Hands-Free microphone check for the call-quality warning
│   ├── CallQualityHelpDialog.cs        # Themed How to fix dialog matching the app's light or dark theme
│   ├── ThemePalette.cs                 # Shared light, dark and High Contrast palette record
│   ├── WindowChrome.cs                 # Shared DWM title bar, border and corner theming
│   ├── ColorMix.cs                     # Shared RGB/ARGB color blending helper
│   ├── InputGainMemory.cs              # Opt-in per-phone Input gain storage under HKCU
│   ├── NotificationIdentity.cs         # Explicit AppUserModelID registration
│   ├── SliderAutomation.cs             # UI Automation and MSAA provider for the Input gain slider
│   ├── TimedOperation.cs               # Deadline and cancellation helper for WinRT calls
│   ├── TuneBridgeClient.cs             # Local pipe client for the companion app
│   ├── PlanetToggle.cs                 # Sun <-> Saturn morphing toggle
│   ├── ConstellationHeaderRenderer.cs  # Procedural deep-universe renderer
│   ├── ConstellationHeaderPanel.cs     # Header, body, buffered and crossfade panels
│   ├── CelestialEventController.cs     # Rare celestial events and mascot Easter egg
│   ├── StudioControls.cs               # Variable fonts, flat slider, status dot and list box
│   └── TrayMenuRenderer.cs             # Themed tray context-menu renderer
├── tests/Audriva.Tests/                # Unit tests for Eclipse IPC, session and headset matchers, Input gain mapping and memory, timed operations
├── scripts/
│   └── Get-RepoMetrics.ps1             # Public GitHub metrics snapshot (no in-app telemetry)
├── docs/
│   ├── ARCHITECTURE.md                 # System design and Windows integration map
│   ├── BLOG_POST.md                    # Technical article draft: phone audio without a virtual cable
│   ├── COMPATIBILITY.md                # Tested phones, adapters, Windows builds and A2DP sink guide
│   ├── CASE_STUDY.md                   # Portfolio write-up of the problem, architecture and results
│   ├── LAUNCH.md                       # Launch checklist and ready-to-adapt copy
│   ├── MAINTAINING.md                  # Triage, review, access and community runbook
│   ├── METRICS.md                      # North Star proxy and weekly metrics snapshot
│   ├── POSITIONING.md                  # Product positioning, audience and brand voice
│   ├── PRESS-KIT.md                    # Boilerplate, brand notes, assets and links for writers
│   ├── QA-CHECKLIST.md                 # Manual and hardware release checklist
│   ├── TESTING.md                      # Clean-VM and feature test steps for volunteers
│   └── images/                         # Screenshots, 3D overview, website hero, icon and social card
├── site/                                # 3D GitHub Pages site (WebGL2 stage, self-hosted fonts, assets, Three.js bundle)
├── packaging/winget/                   # Winget manifests for the portable package
├── Build-Release.ps1                   # Single-file x64 publish script
├── Install-Audriva.ps1                 # Per-user Windows installer and registrar
├── Uninstall-Audriva.ps1               # Clean Windows uninstaller
├── Test-Installer.ps1                  # Isolated install, upgrade, safety and uninstall tests
├── Test-Quality.ps1                    # PowerShell quality suite (static checks + unit tests)
├── Test-StaticQuality.py               # Cross-platform Python static QA suite
├── .editorconfig                       # C# formatting and style rules
├── .gitattributes                      # Line-ending and binary file rules
├── .gitignore                          # Git ignore rules
├── CHANGELOG.md                        # Version history and release notes
├── CODE_OF_CONDUCT.md                  # Community standards
├── CONTRIBUTING.md                     # Contributor and verification guidelines
├── CONTRIBUTORS.md                     # People who helped outside code commits
├── RELEASING.md                        # Step-by-step release runbook for maintainers
├── ROADMAP.md                          # Goals, non-goals and how to help
├── SECURITY.md                         # Security model and reporting policy
├── LICENSE.txt                         # MIT License
└── README.md                           # This file
```

For the internal design, see [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

---

## Privacy and security

- **Local only:** preferences live under `HKCU\Software\Audriva` (`DarkMode`, `LastDeviceId`, `AutoConnect`, `RememberInputGain`). While **Remember input gain per phone** is on, one percentage per phone is stored under `HKCU\Software\Audriva\InputGainLevels`, named with a SHA-256 hash of the device id; turning the option off deletes that subkey. Audriva also registers its notification identity under `HKCU\Software\Classes\AppUserModelId\Audriva.Audriva`, caches a copy of its own icon at `%LOCALAPPDATA%\Audriva\NotificationIcon.png`, and, only when **Start with Windows** is enabled, writes `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\Audriva`. It writes no other files and no logs, and no audio or usage data leaves your machine. It also reads audio endpoint names from the system audio device registry (read-only) to find the phone's input level and to detect when a headset microphone is holding the default output in call mode.
- **No elevated permissions:** runs strictly as `asInvoker`.
- **Single-instance safety:** uses the `Local\Audriva` mutex and activates the running window on duplicate launches.
- **No third-party dependencies:** built only on .NET 10, WinForms, WinRT Bluetooth APIs, documented Win32/COM interfaces, and the UI Automation provider interfaces bundled with the .NET Desktop Runtime.
- **Verifiable releases:** every release ships `.sha256` files for `Audriva.exe` and both PowerShell scripts.

Found a security problem? Report it privately; see [SECURITY.md](SECURITY.md).

---

## Contributing

Ideas, bug reports and pull requests are welcome. Start with [CONTRIBUTING.md](CONTRIBUTING.md), follow the [Code of Conduct](CODE_OF_CONDUCT.md), look at [ROADMAP.md](ROADMAP.md) for what is planned, and browse the open [good first issues](https://github.com/6sEvEn-420/Audriva/issues?q=is%3Aissue+is%3Aopen+label%3A%22good+first+issue%22). You can also help without writing code by testing a clean VM install or your setup ([docs/TESTING.md](docs/TESTING.md), [testers thread #23](https://github.com/6sEvEn-420/Audriva/issues/23)). People who helped outside code commits are listed in [CONTRIBUTORS.md](CONTRIBUTORS.md). Writing about Audriva? Boilerplate, assets and linking guidance are in [docs/PRESS-KIT.md](docs/PRESS-KIT.md); a technical draft lives in [docs/BLOG_POST.md](docs/BLOG_POST.md).

Releases are published by maintainers using [RELEASING.md](RELEASING.md). Product positioning is in [docs/POSITIONING.md](docs/POSITIONING.md), the maintainer runbook is in [docs/MAINTAINING.md](docs/MAINTAINING.md), and the portfolio write-up is [docs/CASE_STUDY.md](docs/CASE_STUDY.md).

Good first contributions:

- Report a bug with exact steps and your Windows build.
- Improve the troubleshooting table or docs.
- Test a clean install in a Windows VM (no Bluetooth needed) or try the features on your phone and adapter; see [docs/TESTING.md](docs/TESTING.md).

---

## Notice and license

- **Working Name Notice:** **Audriva** is a selected working name and has **not undergone formal trademark clearance**. Verify relevant trademark registers before commercial distribution.
- **License:** [MIT License](LICENSE.txt) — Copyright © 2026 Audriva contributors.
