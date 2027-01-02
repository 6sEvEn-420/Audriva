# Contributing to Audriva

Thanks for taking the time to help. Read [ROADMAP.md](ROADMAP.md) for what is planned and [docs/POSITIONING.md](docs/POSITIONING.md) for the product story. People who helped outside code commits are listed in [CONTRIBUTORS.md](CONTRIBUTORS.md). Maintainer triage and review rules are in [docs/MAINTAINING.md](docs/MAINTAINING.md).

## Ways to help

- **Test a clean install without Bluetooth hardware:** follow [docs/TESTING.md](docs/TESTING.md) and report in the [testers issue #23](https://github.com/6sEvEn-420/Audriva/issues/23). About 10–15 minutes in a fresh Windows VM.
- **Test features or hardware:** use the [test report form](https://github.com/6sEvEn-420/Audriva/issues/new?template=test_report.yml) or the [hardware report form](https://github.com/6sEvEn-420/Audriva/issues/new?template=hardware_report.yml).
- **Pick up a small task:** browse the open [good first issues](https://github.com/6sEvEn-420/Audriva/issues?q=is%3Aissue+is%3Aopen+label%3A%22good+first+issue%22) or [help wanted](https://github.com/6sEvEn-420/Audriva/issues?q=is%3Aissue+is%3Aopen+label%3A%22help+wanted%22) tasks. Docs and tests need no Bluetooth hardware.
- **Report a bug:** use the [issue forms](https://github.com/6sEvEn-420/Audriva/issues/new/choose). Security problems go to [SECURITY.md](SECURITY.md), not a public issue.

## Design principles

1. **Keep it small:** no NuGet packages, no background services, no telemetry, no diagnostic log files.
2. **Stay safe with audio:** never change output endpoint master volume, another app's audio session, or the phone's own volume; only the matched A2DP input level or session.
3. **Keep WinForms simple:** keep the existing layout, light/dark palettes, and a small idle footprint in the tray.
4. **Be careful with COM and WinRT:** keep flat `IUnknown` vtable declarations in native order and always detach event handlers during cleanup.

## Code of Conduct

Everyone taking part in this project follows the [Code of Conduct](CODE_OF_CONDUCT.md).

## Report a bug or ask for a feature

- Use the [issue forms](https://github.com/6sEvEn-420/Audriva/issues/new/choose). They ask for the details needed to reproduce a problem.
- For security problems, do not open a public issue. Follow [SECURITY.md](SECURITY.md).
- Search existing issues first to avoid duplicates.

### Issue labels

- **bug**: something does not work as it should.
- **enhancement**: a new feature or an improvement to an existing one.
- **good first issue**: a small task for someone new to the project.
- **advanced**: a larger task that needs design, careful testing and review; good for experienced contributors. Browse the open [advanced issues](https://github.com/6sEvEn-420/Audriva/issues?q=is%3Aissue+is%3Aopen+label%3Aadvanced).
- **help wanted**: open tasks the maintainer would like help with, of any size.
- **needs hardware test**: the change needs checking on a real phone or Bluetooth adapter before it can be closed.
- **testing**: help verifying installs, UI and features without a code change.

Add a label only when it fits. Maintainers may change labels at any time. Browse the open [good first issues](https://github.com/6sEvEn-420/Audriva/issues?q=is%3Aissue+is%3Aopen+label%3A%22good+first+issue%22) or the [help wanted](https://github.com/6sEvEn-420/Audriva/issues?q=is%3Aissue+is%3Aopen+label%3A%22help+wanted%22) tasks.

## Development setup

- Windows 10 (build 19041+) or Windows 11
- [.NET 10 SDK (x64)](https://dotnet.microsoft.com/download/dotnet/10.0)
- Visual Studio 2022 17.14+, Visual Studio 2026, Rider, or VS Code with C# Dev Kit (open `Audriva.sln`)
- Optional: Python 3.9+ for the cross-platform static checks

## Build and verify

```powershell
# Compile Release build
dotnet build Audriva.sln -c Release

# Publish single-file x64 release binary to artifacts\win-x64\Audriva.exe
.\Build-Release.ps1

# Run all quality checks: 99 static checks plus the unit tests (reported as check 100)
.\Test-Quality.ps1
.\Test-Quality.ps1 -Build

# Run automated install, upgrade, safety and uninstall tests (31 checks, isolated sandbox)
.\Test-Installer.ps1

# Optional Python cross-platform static checks (Python 3.9+)
python .\Test-StaticQuality.py
```

Continuous integration runs the same build, tests and checks on every push to `main` and every pull request.

### Automated dependency and security checks

- **Dependabot** (`.github/dependabot.yml`) opens a pull request each week when a GitHub Action or a .NET dependency has a new version. Review it, let CI pass, and merge it like any other change.
- **CodeQL** (`.github/workflows/codeql.yml`) scans the C# code and workflow files on every push to `main`, on pull requests, and weekly. Results appear under **Security → Code scanning**. Do not merge a pull request with a new CodeQL alert until it is fixed or marked as a false positive with a reason.
- **Private vulnerability reports** arrive through GitHub as described in [SECURITY.md](SECURITY.md).

Maintainers: release steps are in [RELEASING.md](RELEASING.md).

Before submitting changes:

- Build with 0 warnings and 0 errors.
- Make sure `.\Test-Quality.ps1` and `.\Test-Installer.ps1` pass without weakening or skipping existing checks.
- Work through the relevant items in [docs/QA-CHECKLIST.md](docs/QA-CHECKLIST.md) on real Bluetooth hardware for audio or connection changes.
- Follow `.editorconfig` and keep diffs small and focused.

## Pull requests

1. Fork the repo and create a branch from `main` (for example `fix/tray-tooltip` or `docs/install-steps`).
2. Make one focused change per pull request.
3. Fill in the pull request template: what changed, why, and how you tested it.
4. Say clearly in the PR if you could not test on real Bluetooth hardware.
5. Link related issues with `Fixes #123` when applicable.
6. Wait for the checks to pass. `main` requires a pull request, one approving review, the CI check (`Build, test and package`) and both CodeQL checks (`Analyze (csharp)` and `Analyze (actions)`). Force pushes and deletions are blocked. The repository owner keeps an admin bypass for release commits.

New features should stay within the principles above. If your idea needs a NuGet package, a background service, network access or admin rights, open an issue first so we can discuss it.

## Commit messages

Use short imperative subjects, for example:

```text
Fix tray tooltip length limit
Add IPC status test for unknown mode
Update README install steps
```

Add a body when the reason is not clear from the subject. Keep commit messages plain and specific.

## Licensing

By contributing, you agree that your contributions are licensed under the [MIT License](LICENSE.txt).
