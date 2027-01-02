# Roadmap

Audriva is one small WinForms app: no virtual audio driver, services, telemetry or NuGet packages. The direction is simple: make it the easiest way to hear phone audio through a Windows PC without a virtual audio cable. The product story lives in [docs/POSITIONING.md](docs/POSITIONING.md); shipped work is in [CHANGELOG.md](CHANGELOG.md).

## Now

### Prove it beyond one setup

We have results for one Windows 11 laptop, one built-in Bluetooth adapter and one phone. These reports are open:

- Windows 10: [#3](https://github.com/6sEvEn-420/Audriva/issues/3)
- USB Bluetooth adapters: [#4](https://github.com/6sEvEn-420/Audriva/issues/4)
- Other Android phones: [#5](https://github.com/6sEvEn-420/Audriva/issues/5)

Confirmed reports go into [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md). Reliability on real setups comes before new features.

### Make install and trust easier

- Keep the winget package current: `Audriva.Audriva` is live in winget at 0.6.2 after [PR #519988](https://github.com/microsoft/winget-pkgs/pull/519988) merged on 1 January 2027; the [0.7.0 update](https://github.com/microsoft/winget-pkgs/pull/524561) is in validation.
- Choose a code-signing path (SignPath Foundation or a certificate) and sign release builds when available.
- Keep shipping `.sha256` files for the app and both scripts and test each minor release on a clean Windows VM ([volunteer steps](docs/TESTING.md), [testers wanted #23](https://github.com/6sEvEn-420/Audriva/issues/23)).
- Keep the README, social preview and 3D overview image consistent.

### Tests and contributor docs

- Keep good-first documentation and test tasks open for new contributors ([#7](https://github.com/6sEvEn-420/Audriva/issues/7), [#8](https://github.com/6sEvEn-420/Audriva/issues/8), [#10](https://github.com/6sEvEn-420/Audriva/issues/10), [#14](https://github.com/6sEvEn-420/Audriva/issues/14), [#15](https://github.com/6sEvEn-420/Audriva/issues/15), [#17](https://github.com/6sEvEn-420/Audriva/issues/17)).
- Keep the version checks, Eclipse pipe tests and Input gain ceiling tests green as the code changes.
- Offer larger, higher-impact work under the [advanced label](https://github.com/6sEvEn-420/Audriva/issues?q=is%3Aissue+is%3Aopen+label%3Aadvanced): connection controller refactor (#29), phone stream level meter (#30), default-output change recovery (#31), Narrator/NVDA flow (#32), power and Bluetooth radio lifecycle (#34), stuck Hands-Free call-mode detection (#35), copyable diagnostics report (#36), UI and accessibility test harness (#37), release provenance and SBOM (#38) and installer integration tests (#39).

## Next

- Grow verified hardware coverage and fix issues found on those setups.
- Improve setup docs from real user questions; keep the FAQ aligned with [docs/POSITIONING.md](docs/POSITIONING.md).
- Make a short demo recording and share it with a small, relevant audience using [docs/LAUNCH.md](docs/LAUNCH.md).

## Not planned

- Virtual audio drivers, background services or administrator rights.
- Network access, telemetry, log files or an auto-updater that downloads files.
- Changing the Windows output endpoint master volume or another app's audio.
- macOS or Linux support.
- ARM64 builds (x64 only).

## How to help

Hardware is not needed for every task. Docs, tests and small UI fixes help too.

1. Read [CONTRIBUTING.md](CONTRIBUTING.md).
2. Test a clean Windows VM install (10–15 minutes, no Bluetooth needed) or try the features and report the result: [docs/TESTING.md](docs/TESTING.md), [testers issue #23](https://github.com/6sEvEn-420/Audriva/issues/23).
3. Pick an open issue, or report your phone, adapter and Windows build with the [hardware report form](https://github.com/6sEvEn-420/Audriva/issues/new?template=hardware_report.yml).
4. Use [docs/METRICS.md](docs/METRICS.md) if you want to see how progress is measured without telemetry.
