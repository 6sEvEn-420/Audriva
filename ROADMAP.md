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

- Get the winget package through review so `winget install Audriva.Audriva` works.
- Choose a code-signing path (SignPath Foundation or a certificate) and sign release builds when available.
- Keep shipping `Audriva.exe.sha256` and test each minor release on a clean Windows VM ([volunteer steps](docs/TESTING.md), [testers wanted #23](https://github.com/6sEvEn-420/Audriva/issues/23)).
- Keep the README, social preview and 3D overview image consistent.

### Accessibility and tests

- Give the Input gain slider and status text clear screen-reader names ([#12](https://github.com/6sEvEn-420/Audriva/issues/12)) and expose the slider value ([#18](https://github.com/6sEvEn-420/Audriva/issues/18)).
- Add cross-file version checks ([#19](https://github.com/6sEvEn-420/Audriva/issues/19)), a stalled Eclipse pipe test ([#20](https://github.com/6sEvEn-420/Audriva/issues/20)) and tests for the Input gain ceiling mapping ([#21](https://github.com/6sEvEn-420/Audriva/issues/21)).
- Keep good-first documentation and test tasks open for new contributors ([#7](https://github.com/6sEvEn-420/Audriva/issues/7), [#8](https://github.com/6sEvEn-420/Audriva/issues/8), [#10](https://github.com/6sEvEn-420/Audriva/issues/10), [#14](https://github.com/6sEvEn-420/Audriva/issues/14), [#15](https://github.com/6sEvEn-420/Audriva/issues/15), [#16](https://github.com/6sEvEn-420/Audriva/issues/16), [#17](https://github.com/6sEvEn-420/Audriva/issues/17)).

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
