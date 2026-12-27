# Security Policy

## Supported Versions

| Version | Supported |
| --- | --- |
| `0.4.0` | Yes |
| `< 0.4.0` | No |

## Security Model

Audriva is designed for a minimal attack surface:
- Runs strictly as **`asInvoker`** — never requests administrator privileges.
- Makes **no network connections**, sends **no telemetry**, and writes **no diagnostic log files**.
- Stores only local user preferences under `HKCU\Software\Audriva`: `DarkMode` (DWORD), `AutoConnect` (DWORD, default `0`), and `LastDeviceId` (string).
- Writes `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\Audriva` only when the user explicitly enables **Start with Windows** (via the tray menu or `Install-Audriva.ps1 -StartWithWindows`).
- Release builds emit `Audriva.exe.sha256` alongside the executable for tamper verification.
- Uses **zero third-party NuGet packages**.
- Only adjusts Core Audio sessions whose owning PID matches `Environment.ProcessId`, explicitly rejecting multi-process sessions (`AUDCLNT_S_NO_SINGLE_PROCESS`).
- Enforces single-instance execution via the per-session mutex `Local\Audriva`.

## Reporting a Vulnerability

If you discover a security or privacy issue (for example, unintended audio-session modification, privilege escalation, or unsafe registry/shortcut handling), please document:
1. Affected version and Windows build.
2. Minimal steps to reproduce.
3. Observed vs. expected behavior and potential impact.

Share the report privately with the project maintainer before public disclosure.
