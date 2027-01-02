# Changelog

All notable changes to **Audriva** are documented in this file.

## Unreleased

### Added

- **Call-quality warning:** while its window is open, Audriva now checks whether the default output is a Bluetooth headset whose Hands-Free microphone is held open by another app (for example a dictation or voice-chat app) and shows **Headset microphone in use — Bluetooth audio is in call quality** in the window, with the holding app named in the tooltip, an accessible alert role and a **How to fix** link that opens the steps to restore stereo in a dialog matching the current light or dark theme (`CallQualityHelpDialog` with the shared `ThemePalette`, dark DWM title bar in dark mode and High Contrast support). The same explanation and steps are in the README FAQ and the site FAQ. The app name is read from whichever app holds the microphone on that PC (friendly display name, several apps joined naturally) and cached in a small bounded table so executables are not re-read every poll; the check is read-only and runs on a 2-second timer only while the window is visible and not minimized, stopping when the app is hidden to the tray or minimized. Added `HeadsetCallQualityMonitor.cs` with unit tests for endpoint-name matching and app-name formatting (29 tests total); both static suites check the read-only detection and the accessible warning (112 Python checks; 99 PowerShell static checks plus the unit test run, reported as check 100). No audio routing, volume or file-write behaviour changed. ([#33](https://github.com/6sEvEn-420/Audriva/issues/33))
- **Content kit:** [docs/BLOG_POST.md](docs/BLOG_POST.md) is a publish-ready technical article on how Audriva receives and controls phone audio without a virtual cable. [docs/PRESS-KIT.md](docs/PRESS-KIT.md) collects boilerplate, facts, limitations, brand notes, assets and links for writers and list maintainers. Refreshed [docs/images/social-preview.png](docs/images/social-preview.png) and [site/assets/social-preview.png](site/assets/social-preview.png) from the live 3D site, added [docs/images/website-hero.png](docs/images/website-hero.png) and [docs/images/icon-256.png](docs/images/icon-256.png), and recorded a 2026-12-30 snapshot in [docs/METRICS.md](docs/METRICS.md).
- **Version consistency checks:** both QA scripts now read the version from `src/Audriva/Audriva.csproj` and compare it against every place in the release version table in `RELEASING.md`, naming each file that does not match. Contributed by [@Nitjsefnie](https://github.com/Nitjsefnie) in [PR #24](https://github.com/6sEvEn-420/Audriva/pull/24); closes #19.
- **Silent Eclipse pipe test:** a new unit test holds a fake Eclipse pipe open without replying and checks that `TuneBridgeClient.TryGetStatus` gives up within its deadline, well before the server lets go, and that the request line was sent. Unit test count went from 17 to 18. Contributed by [@Nitjsefnie](https://github.com/Nitjsefnie) in [PR #26](https://github.com/6sEvEn-420/Audriva/pull/26); closes #20.
- **Unit-tested Input gain mapping:** both directions of the 90% capture ceiling moved out of inline code into two small pure methods, `CaptureLevelToGain` and `GainToCaptureLevel`, each covered by a unit test (20 tests in total), and both static QA checks now also look for the calls. Constants and behaviour are unchanged. Contributed by [@Nitjsefnie](https://github.com/Nitjsefnie) in [PR #27](https://github.com/6sEvEn-420/Audriva/pull/27); closes #21.
- **Malformed Eclipse reply test:** a new unit test sends an invalid JSON reply through the fake Eclipse server and checks that `TuneBridgeClient.TryGetStatus` returns `null`. Unit test count went from 20 to 21. Contributed by [@Michelle632](https://github.com/Michelle632) in [PR #28](https://github.com/6sEvEn-420/Audriva/pull/28); closes #16.
- **Advanced contributor tasks:** added an `advanced` label for larger work and opened four issues under it: refactor the Bluetooth connection lifecycle into a testable controller (#29), add a live peak level meter for the phone stream (#30), detect default playback device changes while connected (#31), and make the full flow usable with Narrator and NVDA (#32).
- **A2DP sink check on the site:** new "Will your PC receive the audio?" section at <https://6seven-420.github.io/Audriva/#a2dp-check> with the copyable PowerShell check and the three possible outcomes (OK, no entry, entry without Audriva listing the phone); the how-it-works callout now links to it. README, the compatibility guide and the blog draft point to the section. No app code changed.
- **Installer integration tests:** new `Test-Installer.ps1` exercises the real install and uninstall scripts in an isolated temp folder and disposable `HKCU` root across 31 checks: fresh install and shortcuts, `-DesktopShortcut` and `-StartWithWindows`, upgrade with theme and remembered Input gain preserved, missing-uninstaller and running-copy guards, paths with spaces, and uninstall with or without `-RemoveSettings`. CI runs it on every push and pull request. The installer scripts gained test-only `AUDRIVA_TEST_REGISTRY_PREFIX` and `AUDRIVA_TEST_DESKTOP_DIR` overrides that default to the exact production paths. Contributed by [@kushi2-droid](https://github.com/kushi2-droid) in [PR #40](https://github.com/6sEvEn-420/Audriva/pull/40); closes #39.
- **Release hardening:** every release now ships `Install-Audriva.ps1.sha256` and `Uninstall-Audriva.ps1.sha256` next to `Audriva.exe.sha256`, in the zip and as separate assets, and the Release workflow verifies every hash before publishing. `Install-Audriva.ps1` no longer embeds a copy of the uninstaller: it copies `Uninstall-Audriva.ps1` from the same folder and stops with a clear message before changing anything if it is missing. No app code changed.

### Changed

- **Simpler shared core code:** Core Audio COM declarations and safe release now live once in `AudioComInterop.cs`; title-bar theming, color blending and slider accessible text each have one shared helper/definition; the unused audio snapshot fields are gone; settings read/write uses one registry helper; `InputGainMemory.Enabled` is cached instead of re-reading the registry; Input gain saves once when a drag ends (keyboard and wheel changes save immediately); `set_anc` JSON is serialized instead of interpolated; and tests dispose their registry keys. Unit tests grew from 24 to 29 (slider value parsing, Core Audio error mapping, cached preference reload and both timed-operation overloads); static checks are now 112 Python and 100 PowerShell (99 static checks plus the unit test run).

### Fixed

- **Core audio and UI review fixes:** capture-endpoint mute and reset state are now reconciled with render sessions, so a muted capture endpoint is cleared on Unmute and a released endpoint is reinitialized cleanly; Core Audio failure HRESULTs are reported as `COMException`; hidden or minimized windows no longer restart audio polling after connecting; `StartAsync()` shares the 12-second deadline and reports `Timed out connecting. Try reconnecting.`; the UI Automation value parser accepts the provider's own `"N% (muted)"` text and the MSAA setter ignores disabled sliders; light-theme warning text meets WCAG AA contrast; tray balloons no longer reuse a previous error icon; and late faults are observed on cancelled opens.
- **Call-quality audio troubleshooting:** the README now explains why phone audio can suddenly sound thin, mono or like a phone call: Bluetooth headphones drop to Hands-Free (call) mode while another app (voice chat, dictation, browser) holds the headset microphone, which limits all PC output to 16 kHz mono. The entry lists the fixes (reconfigure or close that app, pick another microphone, or turn off Handsfree Telephony for the headset) and notes that reconnecting the headset restores stereo. No app code changed. ([#33](https://github.com/6sEvEn-420/Audriva/issues/33))
- **Flaky status test on slow runners:** the unit tests that expect a reply from the fake Eclipse server now pass a 5-second client deadline instead of relying on the short default (150–1500 ms), so a slow first run cannot fail with "Pipe is broken" ([#25](https://github.com/6sEvEn-420/Audriva/issues/25)). No app code changed.
- **Docs consistency sweep:** removed closed issues from the roadmap, corrected the case-study test counts, added `InputGainMemory.cs`, `SliderAutomation.cs` and `TimedOperation.cs` to the README project tree, aligned the maintainer guide with squash merges, and corrected the reduced-motion wording on the site and docs (desktop shows a still 3D frame; the poster is for screens under 1024 px and WebGL failures). Also ticked the verified branch-protection and metrics items in the QA checklist. No app code changed.

## 0.7.0 — Accessible slider, remembered input gain and the 3D site

### Added

- **Screen-reader slider and names:** Input gain now exposes a real UI Automation slider (RangeValue and Value patterns, 0-100, small change 1, large change 10, read-only while disabled) plus an MSAA fallback; value, mute, enabled and focus changes raise accessibility notifications. Status labels announce `Connection status: …` and `Audio status: …`, the Mute button switches between `Mute phone stream` and `Unmute phone stream`, and HelpText/ItemStatus describe disabled and muted states. Uses the UI Automation provider interfaces included with the .NET Desktop Runtime; no new packages.
- **Optional per-phone Input gain memory:** tray menu item **Remember input gain per phone** (off by default). When enabled, the level is stored per phone under `HKCU\Software\Audriva\InputGainLevels` (value names are SHA-256 hashes of the device id), restored once the phone's stream appears on the next connection, and forgotten when the option is turned off. Default behaviour still resets to 100% on every connection; Mute is not remembered.
- **Product and contributor docs:** [docs/POSITIONING.md](docs/POSITIONING.md) (positioning, audience, voice, brand assets), [docs/LAUNCH.md](docs/LAUNCH.md) (channel plan and ready-to-adapt copy), [docs/METRICS.md](docs/METRICS.md) (telemetry-free measures and weekly snapshot), [docs/CASE_STUDY.md](docs/CASE_STUDY.md) (portfolio write-up) and [docs/MAINTAINING.md](docs/MAINTAINING.md) (triage, review, access and launch runbook).
- **Metrics helper:** `scripts/Get-RepoMetrics.ps1` prints a Markdown or JSON snapshot from public GitHub data: release downloads, stars, forks, issue labels, merged pull requests and outside authors. It adds no telemetry to the app.
- **README quickstart and FAQ:** a download/install quick-start line above the fold and answers for three common searches: playing phone audio without a virtual audio cable, using a phone as a PC audio source, and whether Audriva is a virtual audio cable.
- **Tester call and test reports:** [docs/TESTING.md](docs/TESTING.md) gives two volunteer tracks — a clean Windows VM install (10–15 minutes, no Bluetooth needed) and feature/hardware checks. Added a **Test report** issue form, a `testing` label and the pinned [Testers wanted #23](https://github.com/6sEvEn-420/Audriva/issues/23) issue; README, CONTRIBUTING, ROADMAP, COMPATIBILITY and MAINTAINING link to them. No app code changed.
- **One-click release zip:** every release now ships `Audriva-<version>.zip` with `Audriva.exe`, `Audriva.exe.sha256`, `Install-Audriva.ps1` and `Uninstall-Audriva.ps1` in one download. `Build-Release.ps1` creates and verifies the archive, the CI and Release workflows publish it, and README Option A leads with it. The existing v0.6.2 release also has the zip attached. No app code changed.
- **3D landing page:** rebuilt the GitHub Pages site in `site/` at <https://6seven-420.github.io/Audriva/> around a live WebGL2 stage. A fullscreen ray-traced space backdrop (analytic ray-sphere and ray-plane intersections, ring and planet shadow rays, procedural starfield) sits behind a real-time relay rig: phone, Audriva window, speaker, energy ribbons and particles. Scroll scrubs the chapter choreography; the Signal lab drives Input gain and Mute through the app's 90% capture mapping and a 2D scope; How it works highlights each step in 3D. Self-hosted fonts and a tree-shaken Three.js 0.188 vendor bundle (MIT and OFL licences included), with no external requests. Falls back to the WebP poster when WebGL is unavailable or below 1024 px, pauses off-screen, honours `prefers-reduced-motion`, adds a footer motion pause control, and keeps every heading, control and FAQ in semantic HTML. README and the repository homepage link to it. No app code changed.

### Changed

- **Repository access:** `main` now requires a pull request and one approving review for non-admin collaborators, in addition to the CI and CodeQL checks. Force pushes and deletions stay blocked. The unused pending invite for sapeya-dev was revoked; kushi2-droid remains a Write collaborator.
- **Repository topics:** added `a2dp-sink`, `audio-relay` and `virtual-audio-cable`.
- **Social preview:** refreshed to match the 3D overview render and uploaded in GitHub Settings.
- **README overview:** replaced the flat how-it-works diagram with a 3D render of the app: a phone waveform flows into a floating Audriva window and out as one mixed signal to a speaker, under the deep-space sky. Kept the quiet no-driver, no-admin, no-telemetry line. Added direct links to the good first issues, roadmap and contributing guide.
- **Winget package:** the 0.6.2 manifest merged into `microsoft/winget-pkgs` as [pull request #519988](https://github.com/microsoft/winget-pkgs/pull/519988) on 1 January 2027, and winget's public index now serves `Audriva.Audriva` 0.6.2 for `winget install Audriva.Audriva`. The 0.7.0 manifest in `packaging/winget` is submitted as [pull request #524561](https://github.com/microsoft/winget-pkgs/pull/524561); it is in validation, and until it merges winget installs 0.6.2. README, site and docs now say so.
- **Version and tests:** bumped to 0.7.0. Unit tests cover the input gain memory (17 tests total) and both static suites check the accessibility and memory wiring (92 Python checks; 88 PowerShell checks: 87 static plus the unit test run). Updated README, SECURITY, ARCHITECTURE, TESTING, QA checklist, installer messages and issue templates.

## 0.6.2 — Connection open timeout fix

### Fixed

- **Connection attempts cannot hang on "Opening audio stream…".** `OpenAsync` now runs with a hard 12-second deadline and the attempt's cancellation token. If Windows never returns, the wait is cancelled, the connection is detached and released, and the status shows `Timed out opening stream. Try reconnecting.` instead of blocking Disconnect. Late faults from an abandoned call are observed. As before, the connection is closed on disconnect through `Dispose()`, which is the C#/WinRT projection of `IClosable.Close()`. Unit tests cover timeout, caller cancellation and pre-cancelled calls.

## 0.6.1 — Input gain fix

### Fixed

- **Input gain controls the phone's A2DP SNK input level.** Windows creates a hidden capture endpoint for the phone (for example `Microphone (Nothing Phone (4a) Pro A2DP SNK)`) and a render session named after it. Audriva matches both by the connected phone name and the "A2DP" marker. The Input gain slider now drives the capture endpoint's input level. Slider 100% maps to 90% of the Windows capture level, leaving headroom that reduces distortion, clipping and static, and resets on each connection; the render session is kept at 100% and Mute mutes it. If the capture endpoint is unavailable, the slider falls back to the render session volume. Output endpoint master volume and other apps are still never touched. If neither endpoint matches, the controls stay disabled.
- **Unit tests cover session matching.** `tests/Audriva.Tests` now also checks the phone audio session name matcher, including similar phone names, non-A2DP streams and blank names.

## 0.6.0 — Tray polish, accessibility and reliability

### Changed

- **Tray menu follows the theme.** The tray icon's right-click menu now uses the current light or dark palette instead of the default Windows menu. Text, hover, separators, check marks and the submenu arrow all use the app colours.
- **README first-run help.** Added an "If Windows shows a SmartScreen warning" section with the hash check and the **More info → Run anyway** steps for the unsigned exe. Troubleshooting is now grouped into install and first run, phone connection, sound, and the app window and tray.
- **Theme crossfade on high-DPI displays.** The overlay now draws the old and new frames at the panel's real pixel size, so the transition stays sharp at 125–200% scaling.
- **Rapid theme toggles.** Pressing the theme button twice quickly now reverses from the current planet position instead of jumping.
- **High Contrast.** With a Windows High Contrast theme on, Audriva uses system colours, hides the sky and celestial events, and switches the tray menu to the system style. Turning High Contrast off restores the saved light or dark theme. Changes to contrast, colour or animation settings apply while the app is open.
- **Reduced motion.** When Windows animation effects are off, the theme toggle is instant, the status dot does not pulse, and no celestial events run.
- **Input gain slider.** Releasing the mouse outside the window or disabling the slider no longer leaves it stuck in a drag. The mouse wheel over the slider no longer scrolls the page.
- **Cleanup and accessibility.** Window cleanup now runs from both close and dispose paths, so timers, the tray icon, the menu and the tooltip are always released. Holding Enter or Space on the theme toggle no longer flips the theme repeatedly. The status text length is cached instead of measured on every pulse frame.

### Added

- **Start with Windows, hidden in the tray.** When **Start with Windows** is on (tray menu or `Install-Audriva.ps1 -StartWithWindows`), Audriva starts at sign-in with `--tray`. It opens no window and shows only the tray icon. A normal launch still opens the window.
- **Check for updates.** New tray menu item that opens the GitHub Releases page in the default browser. It does not check the version in the background and sends no data. If the browser cannot start, a tray balloon shows the error.
- **Winget manifest for 0.5.1.** `packaging/winget/manifests/a/Audriva/Audriva/0.5.1/` holds the version, installer and locale files for `Audriva.Audriva`. The installer type is `portable`, the URL points to the 0.5.1 `Audriva.exe` release asset, and the manifest lists the .NET 10 Desktop Runtime as a dependency. The README has a winget install option and `RELEASING.md` explains how to update the manifest for a new version.
- **Hardware report issue form.** A new issue form for people who want to add their phone, adapter or Windows build to [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md).
- **Release workflow checks.** The `Release` workflow now checks that the pushed tag matches the version in `Audriva.csproj` and `Install-Audriva.ps1`, runs the same build and static checks as CI, and fills the release notes from the matching `CHANGELOG.md` section. Existing releases keep their notes; edit them in place if needed.

### Fixed

- **Headset menu no longer blocks the window.** Each Audriva Eclipse pipe query now has one deadline covering connect, write and read, for cases where the companion app stalls. A malformed reply with no headset name no longer throws.
- **Reconnect status.** The status stays on `Connecting` with the amber pulse during automatic reconnect backoff instead of briefly showing `Disconnected` between attempts. The pulse also returns when the window is shown from the tray.
- **Connection closed during connect.** A connection that opens and then closes in the same attempt is no longer treated as live.
- **Hidden-window footprint.** Closing to the tray now also stops the audio-session poll; it resumes when the window is shown again. The 1.5-second poll no longer overwrites the Input gain slider while you are dragging it.
- **Audio-session fallback.** When Windows stops exposing an Audriva session, the percentage readout, mute button text and slider appearance now reset together with the disabled controls.
- **Install and uninstall scripts.** The uninstaller now removes the empty `%LOCALAPPDATA%\Audriva` folder, deletes its install folder with `Remove-Item -LiteralPath` from a detached PowerShell process instead of `cmd /c ping ... & rmdir`, and the registered uninstall command uses the full Windows PowerShell path. The embedded fallback uninstaller in `Install-Audriva.ps1` matches `Uninstall-Audriva.ps1`.
- **Release build settings.** The single-file x64 publish options (`Optimize`, `DebugType`, `DebugSymbols`) now apply to Release builds only, so Debug builds keep symbols.
- **Quality checks.** The scripts now verify that only `NotificationIdentity.cs` writes to disk (the cached notification icon) instead of scanning for a few stream types.

## 0.5.1 — Installer and Release Asset Fixes

### Added

- **`Ctrl+T` shortcut.** Switches between light and dark mode, the same as clicking the theme button. The README shortcut list includes it.
- **Release assets.** The `Release` workflow now attaches `Install-Audriva.ps1` and `Uninstall-Audriva.ps1` next to `Audriva.exe` and its SHA-256 file.

### Fixed

- **Install from release files.** `Install-Audriva.ps1` now also finds `Audriva.exe` next to itself, so a release download does not need `-SourceExe`. The error message says where to put the file.
- **Uninstall from Settings.** The installer always copies `Uninstall-Audriva.ps1` to `%LOCALAPPDATA%\Programs\Audriva`, so **Settings → Installed apps → Audriva → Uninstall** works even when the installer runs alone.
- **README during a clean install.** Option A tells users where to get the installer and uninstaller scripts for 0.5.0, and notes that hash letter case does not matter.

## 0.5.0 — Tray Headset Menu and IPC Tests

### Added

- **IPC message tests (`tests/Audriva.Tests`).** A fake Eclipse server on a private test pipe checks the `status`, `set_anc` and `show` request JSON and the parsed reply. `TuneBridgeClient.PipeName` is now a settable internal field (same value `Audriva.Eclipse.Ipc`) so tests can use their own pipe. `Test-Quality.ps1` runs the four tests as check 81.
- **Tray headset menu via Audriva Eclipse IPC.** The tray menu reads headset battery, device name and ANC mode from Audriva Eclipse over the local pipe `Audriva.Eclipse.Ipc` (`TuneBridgeClient.cs`). When a headset is connected in Eclipse, the menu shows a `Headset: <name> · <battery>%` line and an ANC submenu (Off, Transparency, ANC Light / Medium / Deep / Smart) with a check mark on the active mode. It also has an `Open Audriva Eclipse` item that brings the Eclipse window back. These items stay hidden when Eclipse is not running or no headset is connected.

### Documentation and repository

- New README with dark and light screenshots (`docs/images/`), a download section for GitHub Releases, a comparison table, a table of contents, and updated quality-check counts.
- New `CODE_OF_CONDUCT.md` (Contributor Covenant 2.1), `.gitattributes`, pull request template, and bug report and feature request forms.
- New GitHub Actions: `CI` builds, tests, runs the static checks and uploads the release binary. `Release` publishes a GitHub Release with `Audriva.exe` and its SHA-256 file on every `v*` tag.
- `SECURITY.md` documents GitHub private vulnerability reporting. `CONTRIBUTING.md` and `docs/QA-CHECKLIST.md` match the current checks.
- `global.json` pins the .NET 10 SDK, so CI runners with a newer SDK still build with .NET 10.
- New `docs/COMPATIBILITY.md`: tested Windows builds, Bluetooth adapters and phones, the A2DP sink requirement in plain words, a PowerShell check for the sink service, known limitations, and how to share your setup. Linked from the README.
- New `docs/images/social-preview.png` (1280×640) for the GitHub social preview image.
- New `docs/images/how-it-works.png`, a phone → Bluetooth → PC → speakers diagram in the same dark style, shown in the README overview.
- New `RELEASING.md`: release runbook covering version locations, changelog, local checks, annotated tags, watching the workflow, release notes, hash checks, retries, manual release and a final checklist.
- `.github/dependabot.yml` for weekly `nuget` and `github-actions` update pull requests.
- `.github/workflows/codeql.yml`: CodeQL analysis of C# (autobuild) and GitHub Actions workflow files on push to `main`, pull requests, a weekly schedule, and manual runs.
- Added the `needs hardware test` issue label and documented issue labels in `CONTRIBUTING.md`.
- Protected `main`: a pull request needs the CI check (`Build, test and package`) and both CodeQL checks (`Analyze (csharp)` and `Analyze (actions)`) before merge. Documented in `CONTRIBUTING.md`.

### Fixed

- Tray headset client used the old pipe name `Audriva.Tune.Ipc` and could never reach Audriva Eclipse. It now uses `Audriva.Eclipse.Ipc`.
- Renamed the tray item `Open Audriva Tune` to `Open Audriva Eclipse`.
- Tray tooltip text is cut to 63 characters, so a long Bluetooth device name cannot throw when it is set.
- Removed a dead `ReleaseSprites()` call that ran after the celestial event controller was already disposed and cleared.

## 0.4.0 — Studio Redesign, Minimalist Telemetry Copy and Tray QoL

### Added

- **Studio controls (`StudioControls.cs`):**
  - `StudioFonts`: Windows 11 `Segoe UI Variable` optical typography with automatic `Segoe UI` fallback.
  - `FlatVolumeSlider`: flat volume slider replacing the native Win32 `TrackBar`, with mouse drag, wheel, keyboard support, and muted fill/thumb dimming.
  - `StatusIndicatorLabel`: right-aligned readout with a 6 px status dot and a breathing pulse only during `Connecting` / retry.
  - `StudioDeviceListBox`: flat owner-drawn `Audio devices` list with a quiet slate highlight, subtle accent bar, and right-aligned `Connected` tag.
  - `StudioButton`: readable disabled text contrast for `Disconnect` and `Mute` in both themes.
- **UI and UX polish:**
  - Full-width 1 px hairline divider above the footer (`BufferedTableLayoutPanel.TopBorderColor`).
  - Hover-only underline on `Audio settings` (`LinkBehavior.HoverUnderline`).
  - Centered `No devices detected` empty state inside `Audio devices`.
  - Keyboard shortcuts: `Enter` to connect, `F5` / `Ctrl+R` to scan, `Ctrl+M` to toggle mute.
  - Remembers the last connected device (`LastDeviceId` in `HKCU\Software\Audriva`).
- **Tray quality-of-life menu:**
  - Quick-connect `Connect <Device>` item when disconnected.
  - Opt-in `Auto-connect on launch` toggle (`AutoConnect` DWORD, off by default, one-shot per launch).
  - Live `Start with Windows` toggle synced with `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\Audriva`.
- **Release integrity:** `Build-Release.ps1` now generates `artifacts\win-x64\Audriva.exe.sha256`.

### Changed

- Trimmed user-facing copy to the minimalist `Bluetooth audio relay` tone (`Audio devices`, `Connect` / `Disconnect` / `Scan` / `Stop`, `Volume`, `Audio settings`, `Standby` / `Connecting` / `Live` / `Disconnected`, `Hidden in the tray.`, `Open` / `Disconnect` / `Quit`).
- Idle volume readout defaults to `—` until an active session reports a real percentage.
- Wrapped theme-transition overlay teardown in `WM_SETREDRAW` to avoid a flash during handoff.

### Fixed

- Fixed native GDI `Region` leaks by replacing `g.Clip = savedClip` with `g.Save()` / `g.Restore()` in `PlanetToggle`, `ConstellationHeaderRenderer`, and `CelestialEventController`.
- Consolidated `MainForm` fonts into 5 shared cached instances, disposed safely in `Dispose(bool)` after `base.Dispose(disposing)`.
- Fixed mojibake characters in `CelestialEventController` XML doc comments and updated stale comments in `ConstellationHeaderPanel` and `StudioControls`.
- Fixed `WFO1000` .NET 10 WinForms designer serialization attributes across the custom controls.

## 0.3.10 — Cleanup, Packaging and Windows Registration

### Changed and cleaned up

- **Code cleanup (no behavior change):**
  - Consolidated duplicate connection guards into `MainForm.ConnectDeviceAsync`.
  - Added `GetDeviceName`, `ResetPhoneAudioControls`, and `MarkAudioSessionUnavailable` helpers to remove repeated lookup and audio-session reset logic.
  - Reused `MainForm.LoadApplicationIcon()` in `NotificationIdentity` instead of duplicating icon extraction.
  - Grouped mascot draw colours into `MascotPalette` in `CelestialEventController`, removed unused `suitTop`/`suitBottom`/`soundPulse` parameters, and reused `ConstellationHeaderRenderer.SmoothStep`.
  - Removed dead `darkTargetSurface` fields and parameters from `ConstellationHeaderRenderer`, `ConstellationHeaderPanel`, and `UniverseBodyPanel`.
  - Removed dead theme-switch branches (`case PlanetToggle`, unused `largeLabel` check), redundant DWM invalidations, redundant `catch` blocks in `AudioSessionVolumeController`, and the unused `background` parameter from `PlanetToggle.SetPalette`.
- **Documentation and repository layout:**
  - Added `Audriva.sln`, `.editorconfig`, `CONTRIBUTING.md`, `SECURITY.md`, and `docs/ARCHITECTURE.md`.
  - Removed superseded baseline reports (`FINAL-QA-REPORT.md`, `PATCH-REPORT.md`, `RESTORE-NOTES.md`, `STATIC-QA-OUTPUT.txt`, `STATIC-VALIDATION.txt`) and the old `ConstellationHeaderDummy` preview project.
  - Updated `README.md` for `ThemeCrossfadeOverlay`, troubleshooting steps, and the current verification scripts.
  - Updated `.gitignore` to ignore generated `artifacts/`.
- **Windows registration:**
  - Removed a stale `artifacts\win-x64-new` lookup from `Install-Audriva.ps1`.
  - Added `HKCU\Software\Classes\Applications\Audriva.exe` (`FriendlyAppName`) registration in `Install-Audriva.ps1` and matching cleanup in `Uninstall-Audriva.ps1`.

### Added

- **Dark mode header (`ConstellationHeaderRenderer.cs`):**
  - A 55%-height dark sky (`#05070C` to `#1E1E1E`) painted with a live gradient.
  - 420 deterministic stars at several depths, 3 constellations (`Cass`, `Cygnus`, `Sagitta`), and distant deep-space objects, with a readability mask behind text and controls.
- **Random celestial events (`CelestialEventController.cs`):**
  - Shooting Star (60%), Meteor Shower (28%), UFO Flyby (9%) and the Audriva mascot (3%).
  - No timer runs when idle; events suspend immediately and the sky bitmap is released when hidden in the tray.
- **Theme crossfade (`ThemeCrossfadeOverlay`):**
  - 220 ms smoothstep Light ↔ Dark transition with double-buffered snapshots and the morphing Sun ↔ Saturn toggle drawn on top, synced with Windows 11 DWM title-bar caption/text colours.
- **Sun ↔ Saturn toggle (`PlanetToggle.cs`):**
  - Solar corona glow, 8 rotating tapered rays, shaded sphere with cloud bands, rings with a Cassini division, hover lift, and a small scale pulse mid-morph.
- **Per-user Windows registration scripts:**
  - `Install-Audriva.ps1` and `Uninstall-Audriva.ps1` (Start Menu and `AppUserModelID`, Installed apps, `Win+R → Audriva`, `Applications\Audriva.exe`, optional `-DesktopShortcut` and `-StartWithWindows`).

### Fixed

- Removed a horizontal seam during Light ↔ Dark crossfades by using a live shared sky gradient with straight-alpha (`Format32bppArgb`) celestials.
- Removed a flashing rectangle around `Sound settings` by using `BufferedLinkLabel`.
- Fixed the mismatched `Phone volume` `TrackBar` background colour (`palette.Background`).
- Removed blocky child control flashes during theme transitions with `ThemeCrossfadeOverlay` and double-buffered layout panels.

## 0.3.10 (baseline) — Theme transition

- Kept the Audriva 0.3.6 native WinForms appearance, controls, spacing, and exact light/dark palettes.
- Added the 220 ms smoothstep light/dark transition with interpolated Windows 11 caption/text colours.
- Bluetooth, Core Audio, DeviceWatcher, tray, auto-reconnect, and the single-instance mutex work as before.

## 0.3.6 baseline

Based on Audriva 0.3.6. Original source and feature history are retained.
