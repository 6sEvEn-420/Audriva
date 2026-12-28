# Changelog

All notable changes to **Audriva** are documented in this file.

## Unreleased

### Changed
- **Tray menu follows the theme:** the right-click menu of the tray icon now uses the current light or dark palette. Before, it used the Windows default light menu. Text, hover, separators, check marks and the submenu arrow use the app colors.
- **README first-run help:** new section **If Windows shows a SmartScreen warning** explains the hash check and the **More info → Run anyway** steps for the unsigned exe. The troubleshooting section now has groups for install and first run, phone connection, sound, and the app window and tray.
- **High DPI theme transition:** the crossfade overlay now draws the old and new frames at the panel's real pixel size, so the transition stays sharp and aligned on 125–200% display scaling.
- **Rapid theme toggles:** pressing the theme button twice quickly now reverses the transition smoothly from the current planet position instead of jumping.
- **High Contrast:** when a Windows High Contrast theme is on, Audriva uses system colours, hides the sky and celestial events, and uses the system tray menu. Turning High Contrast off restores the saved light or dark theme. A change to Windows contrast, colour or animation settings applies while the app is open.
- **Reduced motion:** when Windows animation effects are off, the theme toggle applies instantly with no crossfade, the status dot does not pulse, and no celestial events run.
- **Input gain slider:** releasing the mouse outside the window or disabling the slider no longer leaves it stuck in a drag, and mouse-wheel input over the slider no longer scrolls the page.
- **Resources and accessibility:** window cleanup now runs from both close and dispose paths, so timers, the tray icon, the menu and the tooltip are always released. Holding Enter or Space on the theme toggle no longer flips the theme repeatedly. The status text length is cached instead of measured on every pulse frame.

### Added
- **Start with Windows, hidden in the tray:** when **Start with Windows** is on (tray menu or `Install-Audriva.ps1 -StartWithWindows`), Audriva starts at sign-in with `--tray`. It opens no window and shows only the tray icon. A normal launch still opens the window.
- **Check for updates:** the tray menu has a new **Check for updates** item. It opens the GitHub Releases page in the default browser. It does not check the version in the background and sends no data. If the browser cannot start, a tray balloon shows the error.
- **Winget manifest for 0.5.1:** `packaging/winget/manifests/a/Audriva/Audriva/0.5.1/` holds the version, installer and locale files for `Audriva.Audriva`. The installer type is `portable`, the URL points to the 0.5.1 `Audriva.exe` release asset, and the manifest lists the .NET 10 Desktop Runtime as a dependency. The README has a winget install option and `RELEASING.md` explains how to update the manifest for a new version.
- **Hardware report issue form:** a new issue form lets owners of working phones, adapters and Windows builds share their setup for [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md).
- **Release workflow checks:** the `Release` workflow now checks that the pushed tag matches the version in `Audriva.csproj` and `Install-Audriva.ps1`, runs the same build and static checks as CI, and fills the release notes from the matching `CHANGELOG.md` section. Existing releases keep their notes; edit them in place if needed.

### Fixed
- **Headset menu never blocks the window:** each Audriva Eclipse pipe query now has one deadline covering connect, write and read, so a stalled companion app cannot freeze the tray menu. A malformed reply with no headset name no longer throws.
- **Reconnect status:** the status now stays on `Connecting` with the amber pulse during automatic reconnect backoff instead of briefly showing `Disconnected` between attempts. The pulse also returns when the window is shown from the tray.
- **Connection close during connect:** a connection that opens and then closes within the same attempt is no longer treated as live.
- **Hidden-window footprint:** closing to the tray now also stops the audio-session poll; it resumes when the window is shown again. The 1.5-second poll no longer overwrites the Input gain slider while you are dragging it.
- **Audio-session fallback:** when Windows stops exposing an Audriva session, the percentage readout, mute button text and slider appearance now reset together with the disabled controls.
- **Install and uninstall scripts:** the uninstaller now removes the empty `%LOCALAPPDATA%\Audriva` folder, deletes its install folder with `Remove-Item -LiteralPath` from a detached PowerShell process instead of `cmd /c ping ... & rmdir`, and the registered uninstall command uses the full Windows PowerShell path. The embedded fallback uninstaller in `Install-Audriva.ps1` matches `Uninstall-Audriva.ps1`.
- **Release optimization scope:** single-file x64 publish settings (`Optimize`, `DebugType`, `DebugSymbols`) now apply to Release builds only, so Debug builds keep symbols.
- **Notification icon cache checks:** the quality scripts now verify that only `NotificationIdentity.cs` writes to disk (the cached notification icon) instead of scanning for a few stream types.

## 0.5.1 — Installer and Release Asset Fixes

### Added
- **Keyboard shortcut `Ctrl+T`:** switches between light and dark mode, the same as a click on the theme button. The README keyboard shortcuts list names it.
- **Release assets:** the `Release` workflow now attaches `Install-Audriva.ps1` and `Uninstall-Audriva.ps1` next to `Audriva.exe` and its SHA-256 file.

### Fixed
- **Install from release files:** `Install-Audriva.ps1` now also finds `Audriva.exe` next to itself, so a release download does not need `-SourceExe`. The error message now says where to put the file.
- **Uninstall from Settings:** the installer always copies `Uninstall-Audriva.ps1` to `%LOCALAPPDATA%\Programs\Audriva`, so **Settings → Installed apps → Audriva → Uninstall** works even when the installer runs alone.
- **README during a clean install:** Option A tells users where to get the installer and uninstaller scripts for 0.5.0, and says that hash letter case does not matter.

## 0.5.0 — Tray Headset Menu & IPC Tests

### Added
- **IPC message tests (`tests/Audriva.Tests`):** a fake Eclipse server on a private test pipe checks the `status`, `set_anc` and `show` request JSON and the parsed reply. `TuneBridgeClient.PipeName` is now a settable internal field (same value `Audriva.Eclipse.Ipc`) so tests can use their own pipe. `Test-Quality.ps1` runs the four tests as check 81.
- **Tray headset menu via Audriva Eclipse IPC:** the tray menu now reads headset battery, device name and ANC mode from Audriva Eclipse over the local pipe `Audriva.Eclipse.Ipc` (`TuneBridgeClient.cs`). When a headset is connected in Eclipse, the menu shows a `Headset: <name> · <battery>%` line and an ANC submenu (Off, Transparency, ANC Light / Medium / Deep / Smart) with a check mark on the active mode. It also has an `Open Audriva Eclipse` item that brings the Eclipse window back. These items stay hidden when Eclipse is not running or no headset is connected.

### Documentation & repository
- New README with real dark and light screenshots (`docs/images/`), a download section for GitHub Releases, a comparison table, a table of contents, and updated quality-check counts.
- New `CODE_OF_CONDUCT.md` (Contributor Covenant 2.1), `.gitattributes`, pull request template, bug report and feature request issue forms.
- New GitHub Actions: `CI` builds, tests, runs static checks, and uploads the release binary; `Release` publishes a GitHub Release with `Audriva.exe` and its SHA-256 file on every `v*` tag.
- `SECURITY.md` now documents GitHub private vulnerability reporting; `CONTRIBUTING.md` and `docs/QA-CHECKLIST.md` match the current checks.
- Added `global.json` to pin the .NET 10 SDK, so CI runners with a newer SDK still build with .NET 10.
- Added `docs/COMPATIBILITY.md`: tested Windows builds, Bluetooth adapters and phones, the A2DP sink requirement in plain words, a PowerShell check for the sink service, known limitations, and how to share your setup. Linked from the README.
- Added `docs/images/social-preview.png` (1280×640) for the GitHub social preview image.
- Added `docs/images/how-it-works.png`, a simple phone → Bluetooth → PC → speakers diagram in the same dark style, shown in the README Overview.
- Added `RELEASING.md`: step-by-step release runbook (version locations, changelog, local checks, annotated tag, workflow watch, release notes, hash check, retry steps, manual fallback, checklist).
- Added `.github/dependabot.yml` for weekly `nuget` and `github-actions` update pull requests.
- Added `.github/workflows/codeql.yml`: CodeQL analysis of C# (autobuild) and GitHub Actions workflow files on push to `main`, pull requests, a weekly schedule, and manual runs.
- Added the `needs hardware test` issue label and documented the issue labels in `CONTRIBUTING.md`.
- Protected `main`: a pull request now needs the CI check (`Build, test and package`) and both CodeQL checks (`Analyze (csharp)` and `Analyze (actions)`) to pass before merge. Documented this in `CONTRIBUTING.md`.

### Fixed
- Tray headset client used the old pipe name `Audriva.Tune.Ipc` and could never reach Audriva Eclipse. It now uses `Audriva.Eclipse.Ipc`.
- Renamed the tray item `Open Audriva Tune` to `Open Audriva Eclipse`.
- Tray tooltip text is now cut to 63 characters, so a long Bluetooth device name cannot throw when it is set.
- Removed a dead `ReleaseSprites()` call that ran after the celestial event controller was already disposed and cleared.

## 0.4.0 — Studio Redesign, Minimalist Telemetry Copy & Tray QoL

### Added
- **Studio controls (`StudioControls.cs`):**
  - `StudioFonts`: Windows 11 `Segoe UI Variable` optical typography with automatic `Segoe UI` fallback.
  - `FlatVolumeSlider`: Minimal flat volume slider replacing the native Win32 `TrackBar`, with mouse drag, wheel, keyboard support, and muted fill/thumb dimming.
  - `StatusIndicatorLabel`: Right-aligned readout with crisp `6px` geometric status dot and lazy zero-idle-CPU breathing pulse during `Connecting` / retry only.
  - `StudioDeviceListBox`: Flat owner-drawn `Audio devices` list with quiet slate highlight, subtle accent bar, and right-aligned `Connected` tag.
  - `StudioButton`: Crisp disabled text contrast for `Disconnect` and `Mute` in both themes.
- **UI & UX polish:**
  - Full-width `1px` hairline divider above the footer (`BufferedTableLayoutPanel.TopBorderColor`).
  - Hover-only underline on `Audio settings` (`LinkBehavior.HoverUnderline`).
  - Centered `No devices detected` empty state inside `Audio devices`.
  - Keyboard shortcuts: `Enter` to connect, `F5` / `Ctrl+R` to scan, `Ctrl+M` to toggle mute.
  - Remembers last connected device (`LastDeviceId` in `HKCU\Software\Audriva`).
- **Tray quality-of-life menu:**
  - Quick-connect `Connect <Device>` item when disconnected.
  - Opt-in `Auto-connect on launch` toggle (`AutoConnect` DWORD, off by default, one-shot per launch).
  - Live `Start with Windows` toggle synced with `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\Audriva`.
- **Release integrity:** `Build-Release.ps1` now automatically generates `artifacts\win-x64\Audriva.exe.sha256`.

### Changed
- Tightened all user-facing copy to match the minimalist `Bluetooth audio relay` tone (`Audio devices`, `Connect` / `Disconnect` / `Scan` / `Stop`, `Volume`, `Audio settings`, `Standby` / `Connecting` / `Live` / `Disconnected`, `Hidden in the tray.`, `Open` / `Disconnect` / `Quit`).
- Idle volume readout defaults to `—` until an active session reports a real percentage.
- Wrapped theme-transition overlay teardown in `WM_SETREDRAW` for a zero-flash handoff.

### Fixed
- Fixed native GDI `Region` leaks by replacing `g.Clip = savedClip` with `g.Save()` / `g.Restore()` in `PlanetToggle`, `ConstellationHeaderRenderer`, and `CelestialEventController`.
- Consolidated `MainForm` fonts into 5 shared cached instances disposed safely in `Dispose(bool)` after `base.Dispose(disposing)`.
- Fixed mojibake characters in `CelestialEventController` XML doc comments and updated stale comments in `ConstellationHeaderPanel` and `StudioControls`.
- Fixed `WFO1000` `.NET 10` WinForms designer serialization attributes across custom controls.

## 0.3.10 — Code Simplification, Pro Packaging & Windows Registration

### Changed & Cleaned
- **Codebase simplification (zero behavior change):**
  - Consolidated duplicate connection guards into `MainForm.ConnectDeviceAsync`.
  - Added `GetDeviceName`, `ResetPhoneAudioControls`, and `MarkAudioSessionUnavailable` helpers to remove repeated lookup and audio-session reset logic.
  - Reused `MainForm.LoadApplicationIcon()` in `NotificationIdentity` instead of duplicating icon extraction.
  - Grouped mascot draw colors into `MascotPalette` in `CelestialEventController`, removed unused `suitTop`/`suitBottom`/`soundPulse` parameters, and reused `ConstellationHeaderRenderer.SmoothStep`.
  - Removed dead `darkTargetSurface` fields/parameters from `ConstellationHeaderRenderer`, `ConstellationHeaderPanel`, and `UniverseBodyPanel`.
  - Removed dead theme-switch branches (`case PlanetToggle`, unused `largeLabel` check), redundant DWM invalidations, redundant `catch` blocks in `AudioSessionVolumeController`, and unused `background` parameter from `PlanetToggle.SetPalette`.
- **Documentation & repository layout:**
  - Added `Audriva.sln`, `.editorconfig`, `CONTRIBUTING.md`, `SECURITY.md`, and `docs/ARCHITECTURE.md`.
  - Removed superseded baseline reports (`FINAL-QA-REPORT.md`, `PATCH-REPORT.md`, `RESTORE-NOTES.md`, `STATIC-QA-OUTPUT.txt`, `STATIC-VALIDATION.txt`) and the old `ConstellationHeaderDummy` preview project.
  - Updated `README.md` to accurately reflect `ThemeCrossfadeOverlay`, troubleshooting steps, and current verification scripts.
  - Updated `.gitignore` to ignore generated `artifacts/`.
- **Windows registration polish:**
  - Cleaned stale `artifacts\win-x64-new` lookup from `Install-Audriva.ps1`.
  - Added `HKCU\Software\Classes\Applications\Audriva.exe` (`FriendlyAppName`) registration in `Install-Audriva.ps1` and matching cleanup in `Uninstall-Audriva.ps1`.

### Added
- **55% Deep-Universe Dark Mode Header (`ConstellationHeaderRenderer.cs`):**
  - Seamless abyssal obsidian sky (`#05070C`) melting smoothly into `#1E1E1E` using a live shared gradient.
  - 420 deterministic multi-depth stars, 3 balanced constellations (`Cass`, `Cygnus`, `Sagitta`), and subtle distant-universe phenomena with readability masking behind text and controls.
- **Rarity-Ranked Random Celestial Events (`CelestialEventController.cs`):**
  - Shooting Star (60%), Meteor Shower (28%), UFO Flyby (9%), and ultra-rare Audriva mascot (3%).
  - 0% timer CPU when idle; suspended immediately and sky bitmap freed when hidden in the tray.
- **Atomic Bitmap Theme Crossfade (`ThemeCrossfadeOverlay`):**
  - 220 ms smoothstep Light ↔ Dark transition with double-buffered snapshots and live morphing Sun ↔ Saturn toggle on top, synced with Windows 11 DWM title-bar caption/text colors.
- **Upgraded Sun ↔ Saturn Toggle (`PlanetToggle.cs`):**
  - Solar corona glow, 8 rotating tapered rays, shaded sphere with cloud bands, Cassini-division rings, hover lift, and mid-morph scale pulse.
- **Per-User Windows Registration Scripts:**
  - `Install-Audriva.ps1` and `Uninstall-Audriva.ps1` (Start Menu + `AppUserModelID`, Installed apps, `Win+R -> Audriva`, `Applications\Audriva.exe`, optional `-DesktopShortcut` and `-StartWithWindows`).

### Fixed
- Eliminated horizontal transition seam during Light ↔ Dark crossfades using a live shared sky gradient paired with straight-alpha (`Format32bppArgb`) celestials.
- Eliminated flashing rectangle around `Sound settings` via `BufferedLinkLabel`.
- Fixed mismatched `Phone volume` `TrackBar` background color (`palette.Background`).
- Eliminated blocky child control flashes during theme transitions via `ThemeCrossfadeOverlay` and double-buffered layout panels.

## 0.3.10 (baseline) — Theme transition

- Retained the Audriva 0.3.6 native WinForms appearance, controls, spacing, and exact light/dark palettes.
- Added the 220 ms smoothstep light/dark transition with interpolated Windows 11 caption/text colors.
- Preserved Bluetooth, Core Audio, DeviceWatcher, tray, auto-reconnect, and single-instance mutex behavior.

## 0.3.6 baseline

Based on Audriva 0.3.6. Original source and feature history are retained.
