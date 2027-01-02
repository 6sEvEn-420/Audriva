# Audriva Architecture

Audriva is a .NET 10 Windows Forms desktop app targeting `net10.0-windows10.0.19041.0` (`x64`). It has no third-party packages. A small console test project (`tests/Audriva.Tests`) covers the Eclipse IPC client, the phone session matcher, the headset call-quality matcher, the Input gain ceiling mapping and optional memory, and timed operations.

## Component map

```text
Program.cs
 ├── Single-instance mutex (Local\Audriva) + Win32 window activation
 ├── NotificationIdentity.Register() (explicit AppUserModelID: Audriva.Audriva)
 └── MainForm (UI shell, lifecycle owner)
      ├── DeviceWatcher ──► BluetoothSource list (generation-guarded UI marshaling)
      ├── AudioPlaybackConnection ──► connect, 12s open deadline and confirmation, bounded auto-reconnect (≤5)
      ├── TimedOperation ──► hard timeout/cancellation for OpenAsync, late-fault observation
      ├── AudioSessionVolumeController ──► Core Audio flat-vtable COM (phone A2DP input level/session only)
      ├── HeadsetCallQualityMonitor ──► read-only Hands-Free microphone check for the call-quality warning
      ├── TuneBridgeClient ──► local pipe to Audriva Eclipse (headset battery, ANC, show)
      ├── ConstellationHeaderPanel / UniverseBodyPanel
      │    ├── ConstellationHeaderRenderer (live gradient + cached straight-alpha bitmap)
      │    ├── CelestialEventController (on-demand 16 ms timer, idle otherwise)
      │    └── PlanetToggle (Sun ↔ Saturn morphing toggle)
      ├── TrayMenuRenderer (light/dark palette for the tray context menu)
      └── ThemeCrossfadeOverlay (220 ms bitmap crossfade, bitmaps released when done)
```

## Key design decisions

### Bluetooth lifecycle (`MainForm.cs`)

- Discovery uses `DeviceInformation.CreateWatcher(AudioPlaybackConnection.GetDeviceSelector())`.
- Callbacks check a thread-safe `_watcherGeneration` (`Interlocked` / `Volatile`) so a stale callback after a restart cannot change UI state.
- `AudioPlaybackConnection` is created before `StartAsync()` / `OpenAsync()` so early `StateChanged` events are not missed. `StartAsync()` and `OpenAsync()` both run through `TimedOperation.RunAsync` with the same 12-second hard deadline and the attempt's cancellation token, so a Windows call that never returns cannot hold `_connecting` forever. On timeout the underlying operation is cancelled (best effort), the connection is detached and released, and the status shows `Timed out connecting. Try reconnecting.` or `Timed out opening stream. Try reconnecting.`. Late faults from an abandoned call are observed. Opening is otherwise confirmed through a `TaskCompletionSource<bool>` with the same 12-second timeout. On failure or exit the connection is detached and disposed; in the C#/WinRT projection `IDisposable.Dispose()` is the `IClosable.Close()` call, so disconnecting closes the WinRT connection. A connection that opens and closes in the same attempt does not count as live.
- Unexpected disconnects start a bounded, cancellable reconnect (up to 5 attempts). If reading the connection state throws, the result is `null` and is not treated as `Closed`.

### Core Audio safety (`AudioSessionVolumeController.cs`)

- `IAudioSessionManager2` and `IAudioSessionControl2` are declared once in `AudioComInterop.cs` as flat `IUnknown` interfaces with base members in native vtable order, along with the other Core Audio interfaces shared by the volume controller and the call-quality monitor and one safe COM release helper. This avoids inheritance layout problems with the .NET COM importer.
- Windows creates a hidden "A2DP SNK" capture endpoint (listed in `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Capture`, active but hidden from normal endpoint enumeration) and a render session named after it. The controller reads the capture endpoint's type/device-name properties (read-only), matches them with `IsPhoneMusicSession` (connected phone name inside parentheses followed by whitespace and the `A2DP` marker), and activates the capture device's volume interface with `IMMDeviceEnumerator.GetDevice`.
- The capture input level is reset to 90% and unmuted once per opened capture endpoint (the reset flag is cleared whenever the endpoint is released), then driven by the Input gain slider. Slider 100% maps to 90% of the Windows capture scalar (`CaptureInputGainCeiling`), leaving headroom that reduces distortion, clipping and static; readings are divided by the same ceiling so the UI stays 0–100%. While that endpoint is in use, the matching render session volume is kept at 100% and Mute is kept in sync across render sessions and the capture endpoint, so an Unmute clears both. Core Audio failure HRESULTs surface as `COMException` so callers handle them without an unhandled-UI error.
- If the capture endpoint is unavailable or fails, the controller falls back to scanning every active render endpoint and adjusting the matched phone session with `ISimpleAudioVolume`. If neither is found, the controls stay disabled.
- Expired sessions and mixed-process sessions (`AUDCLNT_S_NO_SINGLE_PROCESS`) are skipped. There is no fallback to output endpoint master volume.
- If a cached session or capture endpoint disappears between polls, the lookup runs again once before reporting the control unavailable.
- Polling runs only while connected and the window is visible and not minimized: every 1500 ms when a control is available, every 5000 ms when it is not. It stops when hidden to the tray or minimized and resumes immediately when shown or restored.

### Input gain memory and accessibility (`InputGainMemory.cs`, `SliderAutomation.cs`)

- **Remember input gain per phone** is an opt-in tray preference (`RememberInputGain`, DWORD, default 0). `InputGainMemory` caches the enabled flag in memory instead of re-reading the registry on each save. When it is on, `MainForm` saves the slider percentage once a mouse drag completes and immediately for keyboard, wheel or automation changes under `HKCU\Software\Audriva\InputGainLevels` (value name = SHA-256 of the trimmed, upper-case device id) and applies it once per connection after Windows exposes the phone's stream. Disabling the preference deletes the subkey. The default path still resets the slider to 100% (90% of the capture level) on every connection, and Mute is never remembered.
- `FlatVolumeSlider` answers UI Automation's `WM_GETOBJECT` request with a raw provider implementing `IRawElementProviderSimple`, `IRangeValueProvider` and `IValueProvider`: slider control type, range 0-100, small change 1, large change 10, `N%` / `N% (muted)` value text, `Muted` item status when muted, and help text that states when the control is unavailable. Value, mute, enabled and focus changes raise UI Automation/MSAA notifications. Its `IValueProvider.SetValue` accepts the `N%` and `N% (muted)` strings it returns, and its MSAA accessible object reports the same role, value and description to older screen readers while ignoring value writes when the slider is disabled. The provider uses the `UIAutomationProvider`/`UIAutomationTypes` assemblies from the installed Windows Desktop runtime through a framework reference; no NuGet package or WPF UI is added.
- Status labels set explicit accessible names (`Connection status: …`, `Audio status: …`); the Mute button exposes `Mute phone stream` / `Unmute phone stream` with a matching description.

### Headset call-quality warning (`HeadsetCallQualityMonitor.cs`)

- Classic Bluetooth headsets share one radio between A2DP stereo playback and the Hands-Free (call) microphone. Windows 11 switches a headset to Hands-Free mode (16 kHz mono) while any app holds its microphone open, and can stay there after the mic is released. Audriva checks for this while its window is visible so users do not blame the phone relay for call-quality sound.
- Every 2 seconds while the window is visible and not minimized, the read-only monitor resolves the default render endpoint (`Role.Multimedia`), reads the friendly names of the default output and active capture endpoints from the audio-device registry (read-only), and matches a capture endpoint whose name marks it as Hands-Free (`Hands-Free` or `Hands Free`) with the same device name as the output after removing form-factor and profile suffixes (`Hands-Free AG Audio`, `Hands-Free HF Audio`, `Hands-Free`, `Stereo`, `Headset`). The pure name helpers (`NamesReferToSameHeadset`, `IsHandsFreeEndpointName`, `NormalizeHeadsetName`) are unit-tested without hardware. Polling stops when the window is hidden to the tray or minimized and resumes with an immediate check.
- A matched capture endpoint is opened only with `IAudioSessionManager2` to enumerate its sessions (flat COM vtables, same pattern as the phone controller). A non-expired session that is not the system-sounds session (PID 0) and not Audriva means another app is holding the headset microphone. The app shown is always read from the live session on that PC: `FileVersionInfo.FileDescription` when available (falling back to `ProductName`, the executable name, then the process name), cached in a bounded 64-entry path cache so executables are not re-read on every poll. Several holding apps are joined naturally by `FormatAppList` (`A and B`, `A, B and C`) and get plural wording. The monitor never opens an audio stream, changes an endpoint, sets volume or mute, or writes anything.
- The window shows **Headset microphone in use — Bluetooth audio is in call quality** in a dedicated warning row between the buttons and the status line (`AccessibleRole.Alert`, tooltip naming the holding app), with an adjacent **How to fix** link that opens the steps to release the headset microphone and restore stereo. The row takes no space when clear and UI text is only updated when the holder or warning state changes.
- `CallQualityHelpDialog` replaces the system message box with a themed modal dialog built from the active `ThemePalette` (light, dark or High Contrast), the app's Studio fonts and `StudioButton`. In both light and dark themes DWM caption, text, 1 px border and rounded-corner colours come from the same palette as the dialog body (High Contrast keeps system chrome), and the main window's title bar and border follow the palette too. It lists the four numbered steps, puts focus on **OK** (Enter or Escape closes) and offers an **Open Sound settings** link. It scales with the main window's DPI and is disposed after closing.

### Theme transitions and tray behaviour

- The dark-mode sky gradient is painted live on each frame and ends on `currentBackground`, so there is no seam at any window size or animation frame.
- Stars and deep-space objects are cached in a straight-alpha (`Format32bppArgb`) bitmap. Fading it with `ColorMatrix.Matrix33` only changes alpha, which avoids premultiplied RGB darkening.
- During the 220 ms theme toggle, `ThemeCrossfadeOverlay` blends two offscreen snapshots with the live Sun ↔ Saturn toggle on top. Both bitmaps are disposed when the fade finishes.
- When hidden to the tray (`!Visible`), `PauseAllWorkForTray()` stops visual timers, pauses the audio-session poll and the headset call-quality check, and calls `ConstellationHeaderRenderer.ReleaseCache()` to free the cached bitmap. Both audio checks also pause while the window is minimized. Showing or restoring the window resumes them with an immediate refresh.
- High Contrast themes use `SystemColors` instead of the custom palettes and hide the sky and celestial events. With Windows animation effects off, the theme toggle is instant, the status dot does not pulse, and no celestial events run.
- The Eclipse bridge (`TuneBridgeClient`) uses a local named pipe only. Each tray-menu query has one deadline covering connect, write and read, so a stalled companion app cannot block the UI thread.

### Windows registration (per user, no admin)

| Surface | Path |
| --- | --- |
| Install folder | `%LOCALAPPDATA%\Programs\Audriva` |
| Start Menu shortcut | `%APPDATA%\Microsoft\Windows\Start Menu\Programs\Audriva.lnk` (tagged with `System.AppUserModel.ID = Audriva.Audriva`) |
| Installed apps | `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\Audriva` |
| Run dialog (`Win+R`) | `HKCU\Software\Microsoft\Windows\CurrentVersion\App Paths\Audriva.exe` |
| App friendly name | `HKCU\Software\Classes\Applications\Audriva.exe` |
| Toast identity | `HKCU\Software\Classes\AppUserModelId\Audriva.Audriva` (`DisplayName`, `IconUri`) |
| User preferences | `HKCU\Software\Audriva` (`DarkMode` DWORD, `LastDeviceId` string, `AutoConnect` DWORD, `RememberInputGain` DWORD; optional `InputGainLevels` subkey with one DWORD per phone keyed by SHA-256 of the device id while gain memory is on) |
| Notification icon cache | `%LOCALAPPDATA%\Audriva\NotificationIcon.png` (rewritten from the embedded icon at each launch) |
| Optional startup | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` (`Audriva`, with `--tray`) |
