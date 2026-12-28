# Contributing to Audriva

Thanks for helping keep **Audriva** fast, simple, and safe.

## Design Principles

1. **Zero bloat:** No NuGet packages, no background services, no telemetry, no diagnostic log files.
2. **Safety first:** Never fall back to modifying endpoint master volume or another process's audio session.
3. **Preserve WinForms simplicity:** Keep the classic layout, exact light/dark palettes, and minimal idle CPU/RAM in the tray.
4. **Explicit COM & WinRT safety:** Keep flat `IUnknown` vtable declarations in native order and always detach event handlers on cleanup.

## Code of Conduct

Everyone who takes part in this project follows the [Code of Conduct](CODE_OF_CONDUCT.md).

## Report a Bug or Ask for a Feature

- Use the [issue forms](https://github.com/6sEvEn-420/Audriva/issues/new/choose). They ask for the details needed to reproduce a problem.
- For security problems, do **not** open a public issue. Follow [SECURITY.md](SECURITY.md).
- Search existing issues first to avoid duplicates.

### Issue labels

- **bug** — something does not work as it should.
- **enhancement** — a new feature or an improvement to an existing one.
- **good first issue** — a small task for someone new to the project.
- **needs hardware test** — the change needs a check on a real phone or Bluetooth adapter before it is closed.

Add a label only when it fits. Maintainers can change labels at any time.

## Development Setup

- Windows 10 (build 19041+) or Windows 11
- [.NET 10 SDK (x64)](https://dotnet.microsoft.com/download/dotnet/10.0)
- Visual Studio 2022 17.14+ or Visual Studio 2026, Rider, or VS Code with C# Dev Kit (open `Audriva.sln`)
- Optional: Python 3.9+ for the cross-platform static checks

## Build & Verify

```powershell
# Compile Release build
dotnet build Audriva.sln -c Release

# Publish single-file x64 release binary to artifacts\win-x64\Audriva.exe
.\Build-Release.ps1

# Run all quality checks: 80 static checks plus the 4 IPC message tests (reported as check 81)
.\Test-Quality.ps1
.\Test-Quality.ps1 -Build

# Optional Python cross-platform static checks (Python 3.9+)
python .\Test-StaticQuality.py
```

Continuous integration runs the same build, tests, and checks on every push to `main` and every pull request.

### Automated dependency and security checks

- **Dependabot** (`.github/dependabot.yml`) opens a pull request each week when a GitHub Action or a .NET dependency has a new version. Review it, let CI pass, and merge it like any other change.
- **CodeQL** (`.github/workflows/codeql.yml`) scans the C# code and the workflow files on every push to `main`, on pull requests, and weekly. Results are under the repository's **Security → Code scanning** tab. A pull request with a new CodeQL alert should not be merged until the alert is fixed or marked as a false positive with a reason.
- **Private vulnerability reports** arrive through GitHub as described in [SECURITY.md](SECURITY.md).

Maintainers: the release steps are in [RELEASING.md](RELEASING.md).

Before submitting changes:

- Build with **0 warnings and 0 errors**.
- Make sure `.\Test-Quality.ps1` passes completely without weakening existing checks.
- Walk through the relevant items in [docs/QA-CHECKLIST.md](docs/QA-CHECKLIST.md) on real Bluetooth hardware for audio or connection changes.
- Follow the formatting rules in `.editorconfig` and keep diffs minimal and focused.

## Pull Requests

1. Fork the repo and create a branch from `main` (for example `fix/tray-tooltip` or `docs/install-steps`).
2. Make one focused change per pull request.
3. Fill in the pull request template: what changed, why, and how you tested it.
4. Say clearly in the PR if you could **not** test on real Bluetooth hardware.
5. Link related issues with `Fixes #123` when applicable.
6. Wait for the checks to pass. `main` requires the CI check (`Build, test and package`) and both CodeQL checks (`Analyze (csharp)` and `Analyze (actions)`) before a pull request can merge. You can still push directly to `main` as the repository owner, but let the checks pass on pull requests first.

New features should stay within the project principles above. If your idea needs a NuGet package, a background service, network access, or admin rights, open an issue first so we can discuss it.

## Commit Messages

Use short imperative subjects, for example:

```text
Fix tray tooltip length limit
Add IPC status test for unknown mode
Update README install steps
```

Add a body when the reason is not clear from the subject.

## Licensing

By contributing, you agree that your contributions are licensed under the [MIT License](LICENSE.txt).
