# Audriva 0.5.1 — QA and release checklist

Audriva is a selected working name and has not undergone formal trademark clearance.

## A. Automated checks available in the source package

- [x] Cross-platform static source QA script added (`python Test-StaticQuality.py`).
- [x] 82/82 Python static assertions pass.
- [x] 80 PowerShell static checks plus the 4 IPC message tests (reported as check 81) pass with `Test-Quality.ps1`.
- [x] C# delimiter scan passed for all .cs files.
- [x] Project and manifest XML parsed successfully.
- [x] ICO resource directory and image offsets validated.
- [x] Single-file x64 publish script and SHA-256 generation verified through the CI build.
- [x] CI workflow builds, tests, runs the static checks and uploads the release artifacts; the Release workflow publishes them on a `v*` tag.
- [ ] Run `Test-Quality.ps1` on both Windows PowerShell 5.1 and PowerShell 7.
- [x] `dotnet build Audriva.sln -c Release` passes with 0 warnings and 0 errors on the .NET 10 SDK.
- [x] Confirm generated `artifacts\win-x64\Audriva.exe` launches.

The static tests verify source structure and safety invariants. They do not compile C#, invoke WinRT/Core Audio COM, render WinForms controls, or exercise actual Bluetooth hardware.

## B. Bluetooth connection stress tests

- [ ] Complete 50 consecutive connect/disconnect cycles without crash or stale connection.
- [ ] Repeat Connect rapidly; ensure only one connection attempt is active.
- [ ] Disconnect the phone while a connection attempt is in progress; verify no stuck UI or orphaned connection.
- [ ] Refresh the device list while connecting; verify generation guards prevent stale watcher callbacks.
- [ ] Turn the laptop Bluetooth adapter off during playback; confirm clear status and bounded recovery.
- [ ] Turn Bluetooth back on; confirm recovery or a clear manual retry prompt.
- [ ] Move the phone out of range; confirm no endless reconnect loop.
- [ ] Bring the phone back in range; confirm reconnect attempts are bounded and cancellable.
- [ ] Remove and re-pair the phone in Windows; verify stale device IDs are not reused.
- [ ] Pair a second phone; ensure the active connection is not silently replaced.
- [ ] Repeat at least 10 successful connect/disconnect cycles after each release candidate.

## C. Audio quality and routing tests

- [ ] Play phone and laptop media simultaneously; both sources remain audible.
- [ ] Pause/resume phone media; Bluetooth audio resumes without restarting Audriva.
- [ ] Switch Windows default output during playback; verify behaviour and reconnect if Windows replaces the endpoint.
- [ ] Disconnect the active output device (headphones or earbuds) during playback; no crash or stuck state.
- [ ] Reconnect that output device and select it as the default output; audio resumes.
- [ ] Change Windows master volume; normal endpoint-volume behaviour remains intact.
- [ ] Change default playback devices repeatedly; no stale COM session references.
- [ ] Play phone audio for at least 30 minutes, then for several hours; no progressive degradation.
- [ ] Trigger phone notification sounds; no application crash.
- [ ] Measure audio latency, dropouts, clipping/distortion, sample-rate changes and unexpected interruptions.
- [ ] Confirm Audriva never changes shared endpoint master volume.
- [ ] Confirm phone slider/mute remain disabled when no safe, distinct Audriva-owned session exists.

## D. Debugging and fault-injection tests

- [ ] Test with Windows Bluetooth service stopped/unavailable; show a useful error without crashing.
- [ ] Disconnect or disable the default audio endpoint; handle endpoint loss gracefully.
- [ ] Exercise COM calls that return failure HRESULTs; retain useful error detail without terminating the UI.
- [ ] Simulate or induce device-enumeration delays/timeouts; UI remains responsive.
- [ ] Let an audio session expire during inspection; skip stale COM objects safely.
- [ ] Corrupt or remove user settings; restore defaults without crashing.
- [ ] Remove the selected phone from paired devices; explain how to re-pair.
- [ ] Exit while a connection attempt is pending; release connection and watcher resources.
- [ ] Shut down/restart Windows while connected; next launch starts in a clean state.
- [ ] Review all async-void event handlers and background tasks for unobserved exceptions.
- [ ] Review catch blocks for swallowed errors; confirm user-facing messages remain actionable and no persistent logs are written.

## E. Memory and resource leak tests

- [ ] Measure process RAM before, during and after 100 connection cycles.
- [ ] Check RAM returns close to its baseline after disconnect and idle.
- [ ] Check CPU for unnecessary background activity while idle.
- [ ] Check thread count does not increase after repeated reconnects.
- [ ] Check process handle count does not steadily increase.
- [ ] Check COM objects are released after session refresh, disconnect and exit.
- [ ] Check watcher event subscriptions are detached when refreshing devices or exiting.
- [ ] Check no duplicate callbacks accumulate after repeated DeviceWatcher restarts.
- [ ] Check timers stop when disconnected and disposed on exit.
- [ ] Check old Bluetooth connections and async operations do not remain alive after Exit.

## F. Windows integration, DPI and theme tests

- [ ] Test Windows 11 startup and shutdown.
- [ ] Test laptop sleep, hibernation and resume.
- [ ] Test lock/unlock and fast user switching.
- [ ] Test one monitor and multiple monitors with different scaling values.
- [ ] Test 100%, 125%, 150% and 200% scaling; no clipped or overlapping controls.
- [ ] Move the app between monitors with different DPI; verify per-monitor rescaling.
- [ ] Minimize and restore using the taskbar; window returns normally.
- [ ] Close to tray; tray menu and tray double-click restore the window.
- [ ] While connected, close to tray; audio-session polling stops and the status dot does not pulse. Show the window again; polling resumes and the pulse returns if Audriva is still connecting or retrying.
- [ ] Drag the **Input gain** slider while connected; the 1.5-second poll never pulls the thumb back under the pointer mid-drag.
- [ ] Launch a second instance; existing window activates rather than starting another receiver.
- [ ] Change Audriva theme while running; controls update consistently.
- [ ] Press `Ctrl+T`; the theme toggles the same as a click on the theme button, and the choice is saved.
- [ ] Right-click the tray icon in light and dark mode; the menu, hover highlight, separators and check marks match the app theme.
- [ ] Tray **Check for updates** opens the GitHub Releases page in the default browser; if no browser can start, a tray balloon reports the failure.
- [ ] With **Start with Windows** enabled and **Auto-connect on launch** off, sign in again; Audriva starts hidden in the tray (`--tray`) with no window, and double-clicking the tray icon shows it.
- [ ] Toggle **Start with Windows** off; `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\Audriva` is removed.
- [ ] On Windows 11, verify dark title bar and light caption text when Audriva is dark, even if Windows system theme is light.
- [ ] Verify light title bar in Audriva light mode, even if Windows system theme is dark.
- [ ] Verify the taskbar/title/tray icon remains the alien-with-headphones icon.
- [ ] Resize to minimum size; no controls are clipped.

## G. UI and interaction regression tests

- [ ] Single-click a phone: select only.
- [ ] Double-click a real device row: connect only.
- [ ] Double-click the already connected phone: no reconnect.
- [ ] Double-click empty device-list space: no action.
- [ ] Double-click another phone while connected: no silent replacement.
- [ ] Click Disconnect repeatedly: no exception.
- [ ] Refresh repeatedly: no duplicate or stale device entries.
- [ ] Verify Connect/Disconnect buttons enable and disable for each state.
- [ ] Verify tab order, keyboard navigation, Enter/Space activation and slider arrows.
- [ ] Verify empty list instructions and discovery error messages.
- [ ] Verify connected label remains normal foreground color (not green).
- [ ] Verify only the connection state, not volume-session discovery, controls the status readout (`Standby`, `Connecting`, `Live`, `Disconnected`).

## H. Configuration, install and security tests

- [ ] Theme preference survives restart.
- [ ] Missing/corrupt settings recover to defaults.
- [ ] Upgrade preserves settings.
- [ ] Clean install and clean uninstall succeed.
- [ ] Start Menu/desktop shortcuts target the correct executable.
- [ ] App icon appears correctly in Explorer, Start, taskbar and notification area.
- [ ] Run from a folder path containing spaces.
- [ ] Run under a standard user account without administrator privileges.
- [ ] Verify Defender/SmartScreen behavior on the unsigned release assets, and that the README hash check matches the release.
- [ ] Verify app creates no telemetry, analytics, network traffic, audio files or persistent diagnostic logs, and writes only the documented registry keys and `%LOCALAPPDATA%\Audriva\NotificationIcon.png`.

## I. Performance measurements

Record actual measurements; do not infer them from source code. Suggested acceptance targets for the target laptop:

| Measurement | Suggested target |
|---|---|
| Visible idle CPU (5 min) | Average below 1% after discovery settles |
| Tray idle CPU (5 min) | Average below 0.5% |
| Idle private working set | Target below 100 MB; record actual |
| Idle GPU activity | No continuous Audriva-driven activity |
| Idle disk writes | None after launch, apart from OS-managed activity |
| Long playback | No sustained RAM/handle growth over 30 min and multi-hour run |
| UI responsiveness | No perceptible blocking during device refresh or audio-session inspection |
| Startup | Measure cold and warm start; compare against previous release |
| Shutdown | No hanging process or background tasks after Exit |

## J. Release gate

Do not call Audriva production-ready until the Windows build, Windows PowerShell tests, WinForms/DWM rendering, Bluetooth hardware tests, stress/fault tests and performance measurements above have been completed on the target laptop. Independent phone volume remains conditional on Windows exposing a distinct Audriva-owned audio session; no shared endpoint-volume fallback is permitted.

### Additional watcher and resource checks

- [ ] Force/observe a DeviceWatcher abort (for example, restart the Windows Bluetooth service) and confirm Audriva reports discovery stopped unexpectedly rather than silently freezing the list.
- [ ] Refresh devices repeatedly and confirm the old watcher does not update the list after replacement.
- [ ] Exit after opening the tray menu and confirm the process exits cleanly with no lingering tray icon.

### Tray notification wording

- [ ] Verify the close-to-tray balloon title is "Audriva" and the body is "Hidden in the tray."
- [ ] Confirm no promotional wording or instructions appear in the notification.

### Theme-transition regression checks

- [ ] Confirm the app opens with the saved light/dark preference immediately (no startup animation).
- [ ] Toggle light to dark and dark to light; the native light-mode control layout and button appearances must not change.
- [ ] Confirm the transition lasts about 220 ms and animates the client colours and Windows 11 caption/text colours where supported.
- [ ] Click the theme button rapidly more than once; the transition reverses from its current frame without snapping.
- [ ] Close Audriva during a transition; shutdown completes without a timer callback or disposal exception.
- [ ] Recheck Bluetooth discovery, connection, reconnection and tray behavior are unchanged.

### Accessibility and reduced motion

- [ ] Turn on a Windows High Contrast theme; Audriva switches to system colours, the sky and celestial events are hidden, and the tray menu uses the system style.
- [ ] Turn High Contrast off while Audriva is open; the saved light/dark theme returns and the current theme is preserved.
- [ ] Turn off Settings > Accessibility > Visual effects > Animation effects; the theme toggle is instant, the status dot does not pulse, and no celestial events appear.
- [ ] With animations on, theme toggle, crossfade and tray notifications behave as before.
