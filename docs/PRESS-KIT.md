# Audriva press and link kit

Everything a writer, list maintainer or community moderator needs to describe Audriva accurately. Last updated for **v0.7.0** (30 December 2026).

## Boilerplate

**Tagline:** Phone audio, mixed into your PC.

**One sentence:** Audriva is a free Windows app that plays audio from a paired phone through your PC alongside PC sound, without a virtual audio cable.

**Short (about 40 words):**
Audriva is a free, open-source Windows 10/11 app that plays audio from a paired phone through your PC's speakers or headphones, mixed with PC sound. It uses built-in Windows APIs, with no virtual audio driver, admin rights, background service or telemetry.

**Medium (about 90 words):**
Audriva is a Bluetooth audio relay for Windows 10 and 11 (x64). Pair a phone, open Audriva and click Connect: the phone's media audio mixes with whatever your PC is already playing and comes out of your default speakers or headphones. It is built on the native `AudioPlaybackConnection` API in .NET 10 WinForms, so there is no virtual audio cable, kernel driver, admin prompt, background service or telemetry. Input gain and Mute control only the matched phone stream; output volume and other apps are never touched. Free under the MIT License. An A2DP sink Bluetooth adapter is required.

## Quick facts

| | |
| --- | --- |
| Name | Audriva (working name) |
| Category | Bluetooth audio relay / Windows utility |
| Platform | Windows 10 version 2004+ and Windows 11, x64 only (no ARM64) |
| Runtime | .NET 10 Desktop Runtime (x64) |
| Hardware | Bluetooth adapter with A2DP sink support; a paired phone with media audio on; an output device |
| Price and licence | Free, MIT License |
| Latest release | v0.7.0, 30 December 2026 |
| Website | <https://6seven-420.github.io/Audriva/> |
| Source | <https://github.com/6sEvEn-420/Audriva> |
| Releases | <https://github.com/6sEvEn-420/Audriva/releases/latest> |
| Issues and test reports | <https://github.com/6sEvEn-420/Audriva/issues> |
| Maker | Independent project by [@6sEvEn-420](https://github.com/6sEvEn-420). Contributors are credited in [CONTRIBUTORS.md](../CONTRIBUTORS.md). |
| Signing / packaging | `Audriva.exe` is not code-signed (SmartScreen may warn). The app is listed in winget as `Audriva.Audriva` (0.6.2; a 0.7.0 update is in review). |

## What it does

- Receives Bluetooth A2DP audio from a paired phone through Windows' built-in `AudioPlaybackConnection` API and plays it on the default output device, mixed with PC sound.
- Discovers phones with Windows `DeviceWatcher`; remembers the last device and offers opt-in auto-connect and bounded reconnect (up to 5 attempts).
- Finds the phone's hidden "A2DP SNK" capture endpoint and drives its input level: the Input gain slider's 100% maps to 90% of the Windows capture level, leaving headroom against clipping. Falls back to the matched phone render session if the capture endpoint is unavailable.
- Mutes only the phone stream. Output endpoint master volume and other apps are never changed.
- Optional **Remember input gain per phone** tray preference, off by default. When off, the slider resets to 100% on each connection. When on, one percentage per phone is saved under `HKCU\Software\Audriva\InputGainLevels`, keyed by a SHA-256 hash of the device id; turning the option off deletes the saved levels. Mute is never remembered.
- Screen-reader accessible Input gain slider (UI Automation RangeValue and Value patterns plus an MSAA fallback), explicit accessible names for connection and audio status, and a Mute button that switches between `Mute phone stream` and `Unmute phone stream`.
- Per-user install under `%LOCALAPPDATA%\Programs\Audriva` with no administrator rights. Dark mode paints a procedural deep-space sky; light mode uses standard Windows controls.
- No NuGet packages, no telemetry, no network code in the app and no log files.

## Known limits (please keep these in reviews)

- **A2DP sink is required.** Many Bluetooth adapters can only send PC audio to headphones; they cannot receive audio from a phone. No app can change that. The [compatibility guide](COMPATIBILITY.md#how-to-check-before-you-install) explains how to check before installing.
- **One hardware setup confirmed so far:** Windows 11 build 26300, MediaTek MT7921 Bluetooth adapter, Nothing Phone (4a) Pro. Windows 10, USB adapters and other Android phones are open testing requests ([testers thread #23](https://github.com/6sEvEn-420/Audriva/issues/23), [TESTING.md](TESTING.md)).
- **Unsigned executable.** The release includes `.sha256` files for `Audriva.exe` and both PowerShell scripts; SmartScreen may warn on first run.
- **Windows x64 only.** No ARM64 build. iPhones are not tested and do not normally send audio to a PC as an A2DP source.
- **One phone at a time.** It is a relay for one phone stream, not a general-purpose audio mixer or router.
- **Winget version lag.** `winget install Audriva.Audriva` is listed, but the current manifest installs 0.6.2 while the 0.7.0 update is in review; winget's public index can also take a short while to show a newly merged package. The site and README say so.
- **Manual spoken-output pass pending.** The slider's accessibility was verified with UI Automation clients; a manual Narrator/NVDA read-through is still listed on the QA checklist for volunteers.

## What's new in 0.7.0

- Screen-reader-accessible Input gain slider with real UI Automation slider patterns and an MSAA fallback (issues #12 and #18).
- Clearer connection and audio status names and Mute/Unmute button labels.
- Opt-in **Remember input gain per phone** tray option.
- Updated website with a live 3D WebGL stage, scroll-driven walkthrough and an interactive Signal lab at <https://6seven-420.github.io/Audriva/>.

## Story angles

- **No virtual cable.** Receiving phone audio on a PC normally means a kernel audio driver, admin rights and sometimes a background service. Audriva does it with Windows' own `AudioPlaybackConnection` API.
- **The hidden capture endpoint.** Windows creates an "A2DP SNK" capture endpoint for the phone that is hidden from normal device lists. Finding it is what makes Input gain possible when the API has no per-connection volume property.
- **Holding WinRT calls to a deadline.** `OpenAsync` could hang; a small `TimedOperation` helper adds a 12-second deadline, cancellation and late-fault observation.
- **Accessibility for an owner-drawn slider.** A custom-drawn WinForms slider exposes UI Automation's RangeValue and Value patterns through a raw provider, with no third-party packages.
- **Zero-dependency Windows utility.** No NuGet packages, no telemetry, no network access, no log files, per-user install, MIT licence.
- **The site is part of the build.** The landing page runs a real-time ray-traced Saturn backdrop and a 3D relay rig in WebGL2, with a still-image fallback below 1024 px and a still frame under reduced-motion settings. Full write-up: [BLOG_POST.md](BLOG_POST.md).

## Assets

All images below live in this repository. You may reuse them and the Audriva name for coverage and listings of Audriva. Please do not edit screenshots to imply features that are not there, and do not use the name or icon to suggest endorsement.

| Asset | Size | File | Notes |
| --- | --- | --- | --- |
| Social card | 1280×640 PNG | [images/social-preview.png](images/social-preview.png) | Live 3D hero with headline, MIT line and repo URL |
| Website hero | 1600×900 PNG | [images/website-hero.png](images/website-hero.png) | Screenshot of the live 3D site hero |
| 3D overview | 1600×900 PNG | [images/how-it-works.png](images/how-it-works.png) | Approved 3D render: phone → Audriva window → speaker |
| App, dark mode | 809×617 PNG | [images/audriva-dark.png](images/audriva-dark.png) | Real app screenshot |
| App, light mode | 809×617 PNG | [images/audriva-light.png](images/audriva-light.png) | Real app screenshot |
| App icon | 256×256 PNG | [images/icon-256.png](images/icon-256.png) | Extracted from the application icon |
| App icon | 192×192 PNG | [../site/assets/icon-192.png](../site/assets/icon-192.png) | Web icon |
| Phone-to-PC crop | 960×804 WebP | [../site/assets/phone-to-pc.webp](../site/assets/phone-to-pc.webp) | Lightweight hero crop for articles |

Suggested captions:

- *"Audriva's live 3D website: phone audio flows into the Audriva window and out to the speakers."*
- *"Audriva in dark mode: one paired phone, one Connect button, Input gain and Mute."*
- *"How Audriva moves phone audio: A2DP into Windows `AudioPlaybackConnection`, mixed with PC sound and played on the default output."*

## Brand notes

- **Palette:** deep-space navy `#04070D`, signal cyan `#8FD8F2`, Saturn gold `#E2B15F`.
- **Website type:** Space Grotesk (display and UI), Instrument Serif italic (accent lines), JetBrains Mono (labels and code). All self-hosted under the SIL Open Font License.
- **App type:** Segoe UI Variable on Windows 11, Cascadia Mono for numerals and code.
- **Logo:** an alien with headphones, drawn on a deep-space background. Do not recolour or stretch it.
- **Voice:** calm, specific and honest. Say what is tested and what is not. Avoid "game-changing", "revolutionary" or claims that it replaces every audio tool.

## How to link

- **Website (canonical):** <https://6seven-420.github.io/Audriva/>
- **Download:** <https://github.com/6sEvEn-420/Audriva/releases/latest> — link here rather than attaching a specific version's executable.
- **Repository:** <https://github.com/6sEvEn-420/Audriva>
- **Compatibility guide:** <https://github.com/6sEvEn-420/Audriva/blob/main/docs/COMPATIBILITY.md>
- **How to test / testers wanted:** <https://github.com/6sEvEn-420/Audriva/issues/23>
- **Technical architecture:** <https://github.com/6sEvEn-420/Audriva/blob/main/docs/ARCHITECTURE.md>

## Contact

- Questions, bug reports and corrections: open an issue at <https://github.com/6sEvEn-420/Audriva/issues>.
- Security reports: follow [SECURITY.md](../SECURITY.md), not the public issue tracker.
- There is no press email; GitHub issues are the quickest route.
