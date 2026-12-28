# Audriva Architecture

Audriva is a .NET 10 Windows Forms desktop app targeting `net10.0-windows10.0.19041.0` (`x64`). It has no third-party packages. A small console test project (`tests/Audriva.Tests`) covers the Eclipse IPC client.

## Component map

```text
Program.cs
 ├── Single-instance mutex (Local\Audriva) + Win32 window activation
 ├── NotificationIdentity.Register() (explicit AppUserModelID: Audriva.Audriva)
 └── MainForm (UI shell, lifecycle owner)
      ├── DeviceWatcher ──► BluetoothSource list (generation-guarded UI marshaling)
      ├── AudioPlaybackConnection ──► connect, 12s open confirmation, bounded auto-reconnect (≤5)
      ├── AudioSessionVolumeController ──► Core Audio flat-vtable COM (phone A2DP session only)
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
- `AudioPlaybackConnection` is created before `StartAsync()` / `OpenAsync()` so early `StateChanged` events are not missed. Opening is confirmed through a `TaskCompletionSource<bool>` with a 12-second timeout. On failure or exit the connection is torn down. A connection that opens and closes in the same attempt does not count as live.
- Unexpected disconnects start a bounded, cancellable reconnect (up to 5 attempts). If reading the connection state throws, the result is `null` and is not treated as `Closed`.

### Core Audio safety (`AudioSessionVolumeController.cs`)

- `IAudioSessionManager2` and `IAudioSessionControl2` are declared as flat `IUnknown` interfaces with base members in native vtable order. This avoids inheritance layout problems with the .NET COM importer.
- Windows plays the phone's A2DP audio in a system session on an active render endpoint, named after the phone's "A2DP SNK" capture endpoint (for example `Microphone (Pixel 8 A2DP SNK)`). The controller scans every active render endpoint and matches the session display name with `IsPhoneMusicSession`: the connected phone name must sit after `(` (or `（`) and be followed by whitespace and the `A2DP` marker.
- Expired sessions and mixed-process sessions (`AUDCLNT_S_NO_SINGLE_PROCESS`) are skipped. There is no fallback to `IAudioEndpointVolume` (master volume).
- Volume and mute changes apply to every matching session. If a cached session disappears between polls, the scan runs again once before reporting the control unavailable.
- Polling runs only while connected: every 1500 ms when a session is available, every 5000 ms when it is not.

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
| User preferences | `HKCU\Software\Audriva` (`DarkMode` DWORD, `LastDeviceId` string, `AutoConnect` DWORD) |
| Notification icon cache | `%LOCALAPPDATA%\Audriva\NotificationIcon.png` (rewritten from the embedded icon at each launch) |
| Optional startup | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` (`Audriva`, with `--tray`) |
