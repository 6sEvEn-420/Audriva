# Roadmap

Audriva is one small WinForms app: no drivers, services, telemetry or NuGet packages. This page is a direction for the next releases, not a schedule. Shipped work is in [CHANGELOG.md](CHANGELOG.md).

## Where things stand

- **0.6.2** is the latest release. It plays audio from a paired phone on the PC and mixes it with PC sound.
- Input gain controls the phone's hidden A2DP SNK capture level, capped at 90% on the Windows scale to leave headroom.
- The 0.6.2 manifest is submitted to winget in [microsoft/winget-pkgs#519988](https://github.com/microsoft/winget-pkgs/pull/519988). It is waiting for the CLA and moderator review.

## Next

### Tested hardware

We have results for one Windows 11 laptop, one built-in Bluetooth adapter and one phone. Open reports:

- Windows 10: [#3](https://github.com/6sEvEn-420/Audriva/issues/3)
- USB Bluetooth adapters: [#4](https://github.com/6sEvEn-420/Audriva/issues/4)
- Other Android phones: [#5](https://github.com/6sEvEn-420/Audriva/issues/5)

Confirmed reports go into [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md). Bugs found on those setups will be fixed as they come in.

### Install and releases

- Merge the winget package so `winget install Audriva.Audriva` works.
- Code-sign `Audriva.exe` when a certificate is available, which removes the SmartScreen warning.
- Keep releasing `Audriva.exe.sha256` with every build.

### Code and docs

Small tasks for new contributors are labelled [`good first issue`](https://github.com/6sEvEn-420/Audriva/issues?q=is%3Aissue+is%3Aopen+label%3A%22good+first+issue%22). The current batch is documentation fixes and screen-reader names for the controls. Hardware-free unit tests cover the Eclipse bridge, the phone session matcher and `TimedOperation`.

## Not planned

- Virtual audio drivers, background services or administrator rights.
- Network access, telemetry, log files or an auto-updater that downloads files.
- Changing the Windows output endpoint master volume or another app's audio.
- macOS or Linux support.
- ARM64 builds (x64 only).

## How to help

Hardware is not needed for every task. Docs, tests and small UI fixes help too.

1. Read [CONTRIBUTING.md](CONTRIBUTING.md).
2. Pick an open issue, or report your phone, adapter and Windows build with the [hardware report form](https://github.com/6sEvEn-420/Audriva/issues/new?template=hardware_report.yml).
