# Hardware compatibility

Audriva receives phone audio through the Windows `AudioPlaybackConnection` API. If your PC and phone support that, Audriva usually works. This page lists what has been tested and what you can check before installing.

All entries were last checked on **2026-12-28** with **Audriva 0.6.2**.

Only one setup has been confirmed so far. The open hardware-test issues are [#3](https://github.com/6sEvEn-420/Audriva/issues/3) (Windows 10), [#4](https://github.com/6sEvEn-420/Audriva/issues/4) (USB Bluetooth adapter) and [#5](https://github.com/6sEvEn-420/Audriva/issues/5) (another Android phone). You can also help without Bluetooth hardware by testing a [clean Windows VM install](TESTING.md); see the [testers issue #23](https://github.com/6sEvEn-420/Audriva/issues/23).

## The A2DP sink requirement in plain words

Bluetooth audio has two sides:

- A **source** sends audio. Your phone is the source.
- A **sink** receives audio. Your headphones and speakers are normal sinks.

For Audriva, your PC has to be the sink. The phone sends audio to the PC, and Audriva mixes it with the PC's own sound. The Bluetooth profile for this is **A2DP sink** (Windows also writes it as "A2DP SNK").

Many Bluetooth adapters only work as a source. They can send PC audio to a speaker, but they cannot receive audio from a phone. Those adapters will not work with Audriva, and no app can change that. It is a limit of the adapter and its driver.

### How to check before you install

1. Open **Settings → Bluetooth & devices** and pair your phone.
2. Open Audriva and turn on media audio for the phone. It should show up in the **Audio devices** list. If the list stays empty, the PC probably cannot act as a sink.
3. For a closer look, open **Device Manager**, or run this in PowerShell:

   ```powershell
   Get-PnpDevice -ErrorAction SilentlyContinue |
       Where-Object { $_.FriendlyName -like '*A2DP SNK*' } |
       Select-Object Status, FriendlyName
   ```

   An entry with status `OK` and the phone name means Windows has the sink service for that phone.

   The same check, with what each outcome means, is on the [website](https://6seven-420.github.io/Audriva/#a2dp-check).

Common reasons it does not work:

- The Bluetooth adapter is old, or its driver does not include the sink service.
- The phone has media audio turned off for this PC, or is not paired for media.
- The phone is already connected to another sink (earbuds, for example). Most phones do not send audio to two sinks at once.
- A desktop PC has no Bluetooth adapter. Add a USB adapter that supports A2DP sink.

## Tested Windows builds

| Windows edition | Version and build | Architecture | Result |
| --- | --- | --- | --- |
| Windows 11 Home Single Language | 10.0.26300 (build 26300) | x64 | Works. Used for daily testing and the README screenshots. |

## Tested Bluetooth adapters

| Adapter | Driver source | Result |
| --- | --- | --- |
| MediaTek Bluetooth MT7921 (built into a Lenovo laptop) | Windows inbox driver | Works. The phone appears in the device list and connects. |

## Tested phones

| Phone | Pairing and media audio | Result |
| --- | --- | --- |
| Nothing Phone (4a) Pro | Paired in Windows Bluetooth settings; A2DP sink service (`A2DP SNK`) present | Appears in **Audio devices** as `Nothing Phone (4a) Pro`. It is the saved last connected device on the test PC. |

## Not yet tested

These should work, but nobody has recorded a test on this repository yet. Reports are welcome.

| Item | Status |
| --- | --- |
| Windows 10 version 2004 (build 19041) to 22H2 | Supported by design, not tested |
| Windows 11 builds other than 26300 | Supported by design, not tested |
| USB Bluetooth adapters (other brands and chipsets) | Not tested |
| iPhone and other iOS devices | Not tested. iOS does not normally act as an A2DP source to a PC. |
| Other Android phones | Not tested |
| ARM64 devices | Not supported (Audriva is x64 only) |
| Clean Windows VM install (Windows 10 or 11, no phone needed) | Not tested by a volunteer yet; steps in [TESTING.md](TESTING.md) |

## Known limitations

- **One audio path:** the PC has to be the phone's audio sink. A phone playing to earbuds or a speaker will not also play to Audriva.
- **Volume control needs the right Windows endpoints:** Audriva uses the hidden A2DP SNK capture input level when Windows exposes it (slider 100% = 90% of the Windows level, reset per connection) and falls back to the phone's audio session volume if not. If neither matches the phone name, the slider and Mute stay disabled. See "Phone volume limitation" in the README.
- **Windows only:** Audriva uses Windows-only APIs and does not run on Linux or macOS.
- **No virtual driver fallback:** if your adapter cannot act as a sink, Audriva will not install a driver to work around it.

## How to share your setup

If your phone, adapter or Windows build works or fails, tell us so this page stays useful:

1. Open a [hardware report](https://github.com/6sEvEn-420/Audriva/issues/new?template=hardware_report.yml) for a setup that works or fails. If Audriva misbehaves on your setup, use a [bug report](https://github.com/6sEvEn-420/Audriva/issues/new?template=bug_report.yml) instead. For a clean VM install or a feature check, use the [test report form](https://github.com/6sEvEn-420/Audriva/issues/new?template=test_report.yml) or comment in [#23](https://github.com/6sEvEn-420/Audriva/issues/23).
2. Include:
   - Phone model and Android or iOS version
   - Bluetooth adapter name (or PC model if it is built in)
   - Windows edition, version and build (press `Win+R`, run `winver`)
   - Audriva version
   - What happened, and any message Audriva showed
3. Leave out your Bluetooth address and other personal data.

We add entries to the tables above once a maintainer confirms the report.
