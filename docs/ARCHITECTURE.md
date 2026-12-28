# Audriva Architecture

Audriva is a zero-dependency .NET 10 Windows Forms desktop application targeting `net10.0-windows10.0.19041.0` (`x64`), with a small console test project (`tests/Audriva.Tests`) for the Eclipse IPC client.

## Component Map

```text
Program.cs
 ├── Single-instance Mutex (Local\Audriva) + Win32 window activation
 ├── NotificationIdentity.Register() (explicit AppUserModelID: Audriva.Audriva)
 └── MainForm (UI shell, lifecycle owner)
      ├── DeviceWatcher ──► BluetoothSource list (generation-guarded UI marshaling)
      ├── AudioPlaybackConnection ──► connect, 12s open confirmation, bounded auto-reconnect (≤5)
      ├── AudioSessionVolumeController ──► Core Audio flat-vtable COM (Audriva PID only)
      ├── TuneBridgeClient ──► local pipe to Audriva Eclipse (headset battery, ANC, show)
      ├── ConstellationHeaderPanel / UniverseBodyPanel
      │    ├── ConstellationHeaderRenderer (live gradient + cached straight-alpha bitmap)
      │    ├── CelestialEventController (on-demand 16 ms timer, 0% idle CPU)
      │    └── PlanetToggle (Sun ↔ Saturn morphing toggle)
      ├── TrayMenuRenderer (light/dark palette for the tray context menu)
      └── ThemeCrossfadeOverlay (220 ms atomic bitmap crossfade, 0 B RAM at rest)
```

## Key Design Decisions

### 1. Bluetooth Lifecycle (`MainForm.cs`)
- Discovery uses `DeviceInformation.CreateWatcher(AudioPlaybackConnection.GetDeviceSelector())`.
- Every callback checks a thread-safe `_watcherGeneration` (`Interlocked` / `Volatile`) so stale callbacks after a restart cannot mutate UI state.
- `AudioPlaybackConnection` is owned before `StartAsync()` / `OpenAsync()` so early `StateChanged` events are captured, confirmed against a `TaskCompletionSource<bool>` with a 12-second timeout, and torn down cleanly on failure or exit. A connection that opens and closes within the same attempt is not treated as live.
- Unexpected disconnects trigger bounded, cancellable auto-reconnect (up to 5 attempts). Unknown state reads return `null` and are never treated as `Closed`.

### 2. Core Audio Safety (`AudioSessionVolumeController.cs`)
- `IAudioSessionManager2` and `IAudioSessionControl2` are declared as **flat** `IUnknown` interfaces with all base members in native vtable order (avoiding .NET COM-importer inheritance layout bugs).
- Sessions returning `AUDCLNT_S_NO_SINGLE_PROCESS` or belonging to another PID are skipped.
- There is deliberately **no** fallback to `IAudioEndpointVolume` (master volume).
- Polling runs only while connected (`1500 ms` when a session is available, `5000 ms` when unavailable).

### 3. Seamless Theme Transitions & Tray Footprint
- The dark-mode sky gradient is painted **live** in shared band coordinates ending on `currentBackground`, guaranteeing zero horizontal seam at any size or animation frame.
- Stars and deep-space objects live in a straight-alpha (`Format32bppArgb`) cached bitmap so `ColorMatrix.Matrix33` fades only alpha without premultiplied RGB darkening.
- During the 220 ms theme toggle, `ThemeCrossfadeOverlay` blends two offscreen snapshots with the live Sun ↔ Saturn toggle drawn on top, disposing both bitmaps as soon as the fade completes.
- When hidden to the tray (`!Visible`), `PauseAllWorkForTray()` stops visual timers, pauses the audio-session poll and calls `ConstellationHeaderRenderer.ReleaseCache()` to free the cached bitmap. Showing the window again resumes the poll while connected.
- High Contrast themes use `SystemColors` instead of the custom palettes and hide the sky and celestial events. When Windows animation effects are off, the theme toggle applies instantly, the status dot stops pulsing and no celestial events run.
- The Eclipse bridge (`TuneBridgeClient`) is a local named pipe only. Each tray-menu query has one deadline covering connect, write and read, so a stalled companion app cannot block the UI thread.

### 4. Windows Registration (Per-User, No Admin)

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
