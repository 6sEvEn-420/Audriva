# Contributing to Audriva

Thanks for helping keep **Audriva** fast, simple, and safe.

## Design Principles

1. **Zero bloat:** No NuGet packages, no background services, no telemetry, no diagnostic log files.
2. **Safety first:** Never fall back to modifying endpoint master volume or another process's audio session.
3. **Preserve WinForms simplicity:** Keep the classic layout, exact light/dark palettes, and minimal idle CPU/RAM in the tray.
4. **Explicit COM & WinRT safety:** Keep flat `IUnknown` vtable declarations in native order and always detach event handlers on cleanup.

## Development Setup

- Windows 10 (build 19041+) or Windows 11
- [.NET 10 SDK (x64)](https://dotnet.microsoft.com/download/dotnet/10.0)
- Visual Studio 2022/2025, Rider, or VS Code with C# Dev Kit (open `Audriva.sln`)

## Build & Verify

```powershell
# Compile Release build
dotnet build Audriva.sln -c Release

# Publish single-file x64 release binary to artifacts\win-x64\Audriva.exe
.\Build-Release.ps1

# Run all 79 static quality & safety checks
.\Test-Quality.ps1

# Optional Python cross-platform static checks (Python 3.9+)
python .\Test-StaticQuality.py
```

Before submitting changes:
- Build with **0 warnings and 0 errors**.
- Ensure `.\Test-Quality.ps1` passes completely without weakening existing checks.
- Walk through relevant items in [docs/QA-CHECKLIST.md](docs/QA-CHECKLIST.md) on real Bluetooth hardware for audio or connection changes.
- Follow formatting rules in `.editorconfig` and keep diffs minimal and focused.
