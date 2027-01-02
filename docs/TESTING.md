# Help test Audriva

Audriva has been confirmed on one laptop, one Bluetooth adapter and one phone. More reports make it easier for the next person to know whether it will work for them. You do not need a Bluetooth adapter to help: a clean Windows VM tests the download, installer, UI, tray and uninstaller.

- **Public testers thread:** [#23 Testers wanted: clean Windows VM install and feature checks](https://github.com/6sEvEn-420/Audriva/issues/23)
- **Structured report:** [Test report form](https://github.com/6sEvEn-420/Audriva/issues/new?template=test_report.yml)
- **Hardware results:** [hardware report form](https://github.com/6sEvEn-420/Audriva/issues/new?template=hardware_report.yml) (also see [#3](https://github.com/6sEvEn-420/Audriva/issues/3), [#4](https://github.com/6sEvEn-420/Audriva/issues/4), [#5](https://github.com/6sEvEn-420/Audriva/issues/5))
- **Time:** about 10–15 minutes per track, not counting the Windows ISO download or VM creation.

> Automated coverage: `.\Test-Installer.ps1` runs fresh install, upgrade (preserving `HKCU\Software\Audriva` settings), safety checks (missing uninstaller, running installed copy, paths with spaces) and uninstall (with and without `-RemoveSettings`) in an isolated temp folder and disposable `HKCU` registry root in CI. Track A below still verifies the real SmartScreen prompt, Explorer/Start/taskbar UI and signed/unsigned download experience on a clean Windows VM.

## Track A — Clean Windows VM install (no Bluetooth needed)

**What this covers:** a first-time download and install on a fresh Windows 10 (version 2004 or newer, x64) or Windows 11 (x64) machine with no earlier Audriva or .NET 10 Desktop Runtime.

**What you need:** a virtual machine in Hyper-V, VirtualBox, VMware, Proxmox or a cloud VM. Take a snapshot before you start so you can test clean install and clean uninstall more than once.

1. Record the guest Windows edition, version and build (`Win+R` → `winver`).
2. Install the [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) if the VM does not have it.
3. Create a folder for the release files. Download the `Audriva-<version>.zip` asset from [Releases](https://github.com/6sEvEn-420/Audriva/releases/latest) (for example `Audriva-0.7.0.zip`) and extract it into that folder. It contains:
   - `Audriva.exe`
   - `Audriva.exe.sha256`
   - `Install-Audriva.ps1`
   - `Install-Audriva.ps1.sha256`
   - `Uninstall-Audriva.ps1`
   - `Uninstall-Audriva.ps1.sha256`

   The same six files are also attached separately if you want to test that path too.
4. In PowerShell, in that folder, compare the hash with `Audriva.exe.sha256`:

   ```powershell
   Get-FileHash .\Audriva.exe -Algorithm SHA256
   ```

   Letter case does not matter. The scripts have their own `.sha256` files too; compare `Install-Audriva.ps1` and `Uninstall-Audriva.ps1` the same way.
5. Run the installer from the same folder:

   ```powershell
   Set-ExecutionPolicy -Scope Process Bypass -Force
   .\Install-Audriva.ps1
   ```

   Then re-run it with the optional switches to check them too: `.\Install-Audriva.ps1 -DesktopShortcut` and `.\Install-Audriva.ps1 -StartWithWindows`.
6. Walk through the checklist below.
7. Uninstall from **Settings → Apps → Installed apps → Audriva → Uninstall**, then reinstall and try `.\Uninstall-Audriva.ps1 -RemoveSettings`.

### Checklist

- [ ] SmartScreen shows the expected warning for the unsigned exe; after the hash matches, **More info → Run anyway** starts it.
- [ ] Audriva opens from Start Menu search and from `Win+R` → `Audriva`.
- [ ] A Desktop shortcut appears only when `-DesktopShortcut` is used.
- [ ] Light/dark toggle (button and `Ctrl+T`) works; the choice survives quitting and relaunching.
- [ ] Minimize and restore work; no controls are clipped at your display scaling.
- [ ] Close (`×`) hides the window with the **Hidden in the tray.** notification; double-clicking the tray icon (or **Open**) restores it.
- [ ] Launching a second copy focuses the existing window; only one process runs.
- [ ] Tray → **Check for updates** opens the Releases page in the default browser.
- [ ] With **Start with Windows** on, `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\Audriva` exists with `--tray`, and Audriva starts hidden in the tray after sign-in. Turning it off removes the value.
- [ ] The app writes only the documented state: `HKCU\Software\Audriva` (`DarkMode`, `LastDeviceId`, `AutoConnect`, `RememberInputGain`, and the optional `InputGainLevels` subkey only while gain memory is on), its notification identity under `HKCU\Software\Classes\AppUserModelId\Audriva.Audriva`, and `%LOCALAPPDATA%\Audriva\NotificationIcon.png`. No log files.
- [ ] Uninstall removes `%LOCALAPPDATA%\Programs\Audriva`, the Start Menu and Desktop shortcuts, the `Run` value and the notification icon cache. `-RemoveSettings` also removes `HKCU\Software\Audriva`; without it, saved settings stay for a reinstall.
- [ ] The device list is empty or shows no phone; that is expected without Bluetooth and does not fail this track.

## Track B — Feature and hardware test (phone with A2DP sink)

**What this covers:** real audio from a paired phone, mixed with PC sound.

**What you need:** a Bluetooth adapter that supports A2DP sink (see [COMPATIBILITY.md](COMPATIBILITY.md#how-to-check-before-you-install)) and a phone paired with media audio on.

1. Pair the phone in **Settings → Bluetooth & devices**, open Audriva and click **Scan** if the phone is not listed.
2. Select the phone and click **Connect** (or press `Enter`, or double-click the row).
3. Play music on the phone. It should play through the PC's default output alongside PC sound.
4. Check the list below and note any message Audriva shows.
5. Report the result in [#23](https://github.com/6sEvEn-420/Audriva/issues/23), the [Test report form](https://github.com/6sEvEn-420/Audriva/issues/new?template=test_report.yml), or the matching hardware issue (#3 Windows 10, #4 USB adapter, #5 another phone).

### Checklist

- [ ] The phone appears in **Audio devices** and connects within a few seconds.
- [ ] Phone audio and PC audio play at the same time; pausing and resuming on the phone works without restarting Audriva.
- [ ] **Input gain** starts at 100% and changes only the phone stream. At 100% the hidden Windows `A2DP SNK` input is at 90%; at 50% it is at 45%. The Windows output volume and other apps do not change.
- [ ] **Mute** / **Unmute** silences and restores only the phone stream.
- [ ] With a Bluetooth headset as the Windows default output, have another app hold its microphone (for example a dictation or voice-chat app): the window shows **Headset microphone in use — Bluetooth audio is in call quality** within a few seconds, the tooltip names the app, and **How to fix** opens the steps to restore stereo in a dialog matching the current light or dark theme. Close that app: the warning clears. The warning changes no volume, endpoint or other app.
- [ ] Disconnect and reconnect work; closing to the tray keeps the audio playing and stops polling until the window returns.
- [ ] **Auto-connect on launch** reconnects to the last phone when Audriva starts.
- [ ] Turning Bluetooth off and on recovers or offers a clear manual retry; reconnect attempts are bounded.
- [ ] With **Remember input gain per phone** off (the default), Input gain starts at 100% on every connection. Turn the tray option on, set Input gain to 50%, disconnect and reconnect: the slider returns to 50%. Change it to 70%, quit and relaunch, then connect: it returns to 70%. Turn the option off: the saved levels are removed and the next connection starts at 100%.
- [ ] Narrator or NVDA announces Input gain as a slider with its 0-100 value, announces changes made with the mouse, keyboard or screen-reader controls, reports a clear muted state, and reads the status labels and Mute/Unmute button with clear names.

## How to report

Use the [#23 testers thread](https://github.com/6sEvEn-420/Audriva/issues/23), the [Test report form](https://github.com/6sEvEn-420/Audriva/issues/new?template=test_report.yml), or a hardware issue where it fits. Please include:

- Track and result (pass, partial, fail)
- VM software and guest Windows edition/build, or your PC model and phone
- Bluetooth adapter and driver source if audio is involved
- Audriva version
- Install method and flags
- What passed, what failed, and the exact message or screenshot for failures

Leave out Bluetooth addresses, phone numbers and other personal data. Security problems go to [SECURITY.md](../SECURITY.md), not a public issue.

A clean pass helps as much as a failure. Confirmed results are recorded in [QA-CHECKLIST.md](QA-CHECKLIST.md) and [COMPATIBILITY.md](COMPATIBILITY.md), and testers are listed in [CONTRIBUTORS.md](../CONTRIBUTORS.md) if they would like to be.
