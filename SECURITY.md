# Security Policy

## Supported Versions

| Version | Supported |
| --- | --- |
| `0.5.1` | Yes |
| `< 0.5.1` | No |

## Reporting a Vulnerability

**Do not open a public issue for security problems.**

Use GitHub private vulnerability reporting:

1. Open the [Security tab](https://github.com/6sEvEn-420/Audriva/security) of the repository.
2. Click **Report a vulnerability**.
3. Describe the problem.

Please include:

1. Affected version and Windows build.
2. Minimal steps to reproduce.
3. Observed vs. expected behavior and potential impact.

You can expect an acknowledgement within a few days. Please give the maintainer time to release a fix before public disclosure.

## Scope

In scope:

- Audriva.exe and the PowerShell scripts in this repository.
- Unintended audio-session or endpoint-volume modification.
- Privilege escalation, unsafe registry or shortcut handling.
- Unexpected file writes outside the documented notification icon cache.

Out of scope:

- Windows Bluetooth or audio driver defects.
- Problems that need administrator rights or physical access to an unlocked PC.
- Third-party apps that read the same public registry keys.

## Security Model

Audriva is designed for a minimal attack surface:

- Runs strictly as **`asInvoker`** — never requests administrator privileges.
- Makes **no network connections**, sends **no telemetry**, and writes **no diagnostic log files**.
- Stores only local user preferences under `HKCU\Software\Audriva`: `DarkMode` (DWORD), `AutoConnect` (DWORD, default `0`), and `LastDeviceId` (string).
- Writes one cached copy of its own icon to `%LOCALAPPDATA%\Audriva\NotificationIcon.png` at each launch and registers `HKCU\Software\Classes\AppUserModelId\Audriva.Audriva` (`DisplayName`, `IconUri`) so tray notifications show the Audriva name and icon. It writes no other files and no logs.
- Writes `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\Audriva` only when the user explicitly enables **Start with Windows** (via the tray menu or `Install-Audriva.ps1 -StartWithWindows`).
- Release builds emit `Audriva.exe.sha256` alongside the executable for tamper verification.
- Uses **zero third-party NuGet packages**.
- Only adjusts Core Audio sessions whose owning PID matches `Environment.ProcessId`, explicitly rejecting multi-process sessions (`AUDCLNT_S_NO_SINGLE_PROCESS`).
- Enforces single-instance execution via the per-session mutex `Local\Audriva`.
- The optional local pipe `Audriva.Eclipse.Ipc` talks only to the companion app on the same computer and carries no audio data.
