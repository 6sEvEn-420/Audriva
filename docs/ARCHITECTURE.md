# Audriva Architecture

Audriva is a .NET 10 Windows Forms desktop app targeting `net10.0-windows10.0.19041.0` (`x64`). It has no third-party packages. A small console test project (`tests/Audriva.Tests`) covers the Eclipse IPC client, the phone session matcher, the Input gain ceiling mapping and optional memory, and timed operations.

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
- `AudioPlaybackConnection` is created before `StartAsync()` / `OpenAsync()` so early `StateChanged` events are not missed. `OpenAsync()` runs through `TimedOperation.RunAsync` with a 12-second hard deadline and the attempt's cancellation token, so a Windows call that never returns cannot hold `_connecting` forever. On timeout the underlying operation is cancelled (best effort), the connection is detached and released, and the status shows `Timed out opening stream. Try reconnecting.`. Late faults from an abandoned call are observed. Opening is otherwise confirmed through a `TaskCompletionSource<bool>` with the same 12-second timeout. On failure or exit the connection is detached and disposed; in the C#/WinRT projection `IDisposable.Dispose()` is the `IClosable.Close()` call, so disconnecting closes the WinRT connection. A connection that opens and closes in the same attempt does not count as live.
- Unexpected disconnects start a bounded, cancellable reconnect (up to 5 attempts). If reading the connection state throws, the result is `null` and is not treated as `Closed`.

### Core Audio safety (`AudioSessionVolumeController.cs`)

- `IAudioSessionManager2` and `IAudioSessionControl2` are declared as flat `IUnknown` interfaces with base members in native vtable order. This avoids inheritance layout problems with the .NET COM importer.
- Windows creates a hidden "A2DP SNK" capture endpoint (listed in `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Capture`, active but hidden from normal endpoint enumeration) and a render session named after it. The controller reads the capture endpoint's type/device-name properties (read-only), matches them with `IsPhoneMusicSession` (connected phone name inside parentheses followed by whitespace and the `A2DP` marker), and activates the capture device's volume interface with `IMMDeviceEnumerator.GetDevice`.
- The capture input level is reset to 90% and unmuted once per connection, then driven by the Input gain slider. Slider 100% maps to 90% of the Windows capture scalar (`CaptureInputGainCeiling`), leaving headroom that reduces distortion, clipping and static; readings are divided by the same ceiling so the UI stays 0–100%. While that endpoint is in use, the matching render session volume is kept at 100% and Mute controls the render session's mute state.
- If the capture endpoint is unavailable or fails, the controller falls back to scanning every active render endpoint and adjusting the matched phone session with `ISimpleAudioVolume`. If neither is found, the controls stay disabled.
- Expired sessions and mixed-process sessions (`AUDCLNT_S_NO_SINGLE_PROCESS`) are skipped. There is no fallback to output endpoint master volume.
- If a cached session or capture endpoint disappears between polls, the lookup runs again once before reporting the control unavailable.
- Polling runs only while connected: every 1500 ms when a control is available, every 5000 ms when it is not.

### Input gain memory and accessibility (`InputGainMemory.cs`, `SliderAutomation.cs`)

- **Remember input gain per phone** is an opt-in tray preference (`RememberInputGain`, DWORD, default 0). When it is on, `MainForm` saves the slider percentage on change under `HKCU\Software\Audriva\InputGainLevels` (value name = SHA-256 of the trimmed, upper-case device id) and applies it once per connection after Windows exposes the phone's stream. Disabling the preference deletes the subkey. The default path still resets the slider to 100% (90% of the capture level) on every connection, and Mute is never remembered.
- `FlatVolumeSlider` answers UI Automation's `WM_GETOBJECT` request with a raw provider implementing `IRawElementProviderSimple`, `IRangeValueProvider` and `IValueProvider`: slider control type, range 0-100, small change 1, large change 10, `N%` / `N% (muted)` value text, `Muted` item status when muted, and help text that states when the control is unavailable. Value, mute, enabled and focus changes raise UI Automation/MSAA notifications. Its MSAA accessible object reports the same role, value and description to older screen readers. The provider uses the `UIAutomationProvider`/`UIAutomationTypes` assemblies from the installed Windows Desktop runtime through a framework reference; no NuGet package or WPF UI is added.
- Status labels set explicit accessible names (`Connection status: …`, `Audio status: …`); the Mute button exposes `Mute phone stream` / `Unmute phone stream` with a matching description.

### Theme transitions and tray behaviour

- The dark-mode sky gradient is painted live on each frame and ends on `currentBackground`, so there is no seam at any window size or animation frame.
- Stars and deep-space objects are cached in a straight-alpha (`Format32bppArgb`) bitmap. Fading it with `ColorMatrix.Matrix33` only changes alpha, which avoids premultiplied RGB darkening.
- During the 220 ms theme toggle, `ThemeCrossfadeOverlay` blends two offscreen snapshots with the live Sun ↔ Saturn toggle on top. Both bitmaps are disposed when the fade finishes.
- When hidden to the tray (`!Visible`), `PauseAllWorkForTray()` stops visual timers, pauses the audio-session poll, and calls `ConstellationHeaderRenderer.ReleaseCache()` to free the cached bitmap. Showing the window again resumes the poll while connected.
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
