# Security Policy

## Supported versions

| Version | Supported |
| --- | --- |
| `0.7.0` | Yes |
| `< 0.7.0` | No |

## Reporting a vulnerability

**Do not open a public issue for security problems.**

Use GitHub private vulnerability reporting:

1. Open the [Security tab](https://github.com/6sEvEn-420/Audriva/security) of the repository.
2. Click **Report a vulnerability**.
3. Describe the problem.

Please include:

1. Affected version and Windows build.
2. Minimal steps to reproduce.
3. Observed vs. expected behavior, and the impact you see.

You can expect an acknowledgement within a few days. Please give the maintainer time to release a fix before public disclosure.

## Scope

In scope:

- Audriva.exe and the PowerShell scripts in this repository.
- Unintended audio-session or endpoint-volume changes.
- Privilege escalation, unsafe registry or shortcut handling.
- Unexpected file writes outside the documented notification icon cache.

Out of scope:

- Windows Bluetooth or audio driver defects.
- Problems that require administrator rights or physical access to an unlocked PC.
- Third-party apps that read the same public registry keys.

## Security model

Audriva is built to keep its attack surface small:

- Runs as **`asInvoker`** and never requests administrator privileges.
- Makes no network connections, sends no telemetry, and writes no diagnostic log files.
- Stores local preferences under `HKCU\Software\Audriva`: `DarkMode` (DWORD), `AutoConnect` (DWORD, default `0`), `RememberInputGain` (DWORD, default `0`), and `LastDeviceId` (string). While the optional **Remember input gain per phone** preference is on, it also stores one DWORD percentage (0-100) per phone under `HKCU\Software\Audriva\InputGainLevels`, named with a SHA-256 hash of the normalised device id; turning that preference off deletes the subkey.
- At each launch, writes a cached copy of its own icon to `%LOCALAPPDATA%\Audriva\NotificationIcon.png` and registers `HKCU\Software\Classes\AppUserModelId\Audriva.Audriva` (`DisplayName`, `IconUri`) so tray notifications show the Audriva name and icon. It writes no other files and no logs.
- Writes `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\Audriva` only when the user turns on **Start with Windows** (tray menu or `Install-Audriva.ps1 -StartWithWindows`).
- Release builds ship `Audriva.exe.sha256`, `Install-Audriva.ps1.sha256` and `Uninstall-Audriva.ps1.sha256` next to the released files, and the Release workflow checks each hash before publishing.
- Uses no third-party NuGet packages.
- Only adjusts a Core Audio session or the hidden A2DP SNK capture input level when its display name strictly matches the connected phone inside parentheses followed by the "A2DP" marker (for example `Microphone (Pixel 8 A2DP SNK)`). Other apps, system sounds and mixed-process sessions (`AUDCLNT_S_NO_SINGLE_PROCESS`) are never touched. Output endpoint master volume is never changed.
- Reads the hidden A2DP SNK capture endpoint name from `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Capture` (read-only) to find the phone's input level. It does not write to that key.
- Enforces single-instance execution with the per-session mutex `Local\Audriva`.
- The optional local pipe `Audriva.Eclipse.Ipc` only talks to the companion app on the same computer and carries no audio.

## Repository access

- `main` is protected: force pushes and deletions are disabled, and CI plus both CodeQL checks must pass.
- Pull requests need one approving review for non-admin collaborators. Only the owner account has Admin access.
- Write access is kept to trusted repeat contributors. Most contributors should work from a fork and open a pull request.
- Never commit signing keys, tokens or recovery codes. Report access problems through GitHub private vulnerability reporting.
