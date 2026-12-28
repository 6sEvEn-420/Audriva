# Hardware compatibility

Audriva receives phone audio with the Windows `AudioPlaybackConnection` API. If your PC and phone support that, Audriva usually works. This page lists what has been tested and what you can check before you install.

All entries were last checked on **2026-12-28** with **Audriva 0.5.1**.

## The A2DP sink requirement in plain words

Bluetooth audio has two sides:

- A **source** sends audio. Your phone is the source.
- A **sink** receives audio. Your headphones and speakers are normal sinks.

For Audriva, **your PC must act as a sink**. The phone sends its audio to the PC, and Audriva mixes it with the PC's own sound. This Bluetooth profile is called **A2DP sink** (also written as "A2DP SNK" in Windows).

Many Bluetooth adapters can only act as a source. They send PC audio to a speaker, but they cannot receive audio from a phone. Those adapters cannot work with Audriva, and no app can fix that. It is a limit of the adapter and its driver.

### How to check before you install

1. Open **Settings → Bluetooth & devices** and pair your phone.
2. Open Audriva. Your phone should appear in the **Audio devices** list when its media audio is on. If the list stays empty, the PC likely cannot act as a sink.
3. For a closer look, open **Device Manager** (or run this in PowerShell):

   ```powershell
   Get-PnpDevice -ErrorAction SilentlyContinue |
       Where-Object { $_.FriendlyName -like '*A2DP SNK*' } |
       Select-Object Status, FriendlyName
   ```

   An entry with status `OK` and the phone name shows that Windows has the sink service for that phone.

Common reasons it does not work:

- The Bluetooth adapter is old or its driver does not include the sink service.
- The phone has media audio turned off for this PC, or it is not paired for media.
- A phone that is already connected to another sink (for example, earbuds) does not send audio to the PC at the same time.
- A desktop PC has no Bluetooth adapter at all. Add a USB adapter that supports A2DP sink.

## Tested Windows builds

| Windows edition | Version and build | Architecture | Result |
| --- | --- | --- | --- |
| Windows 11 Home Single Language | 10.0.26300 (build 26300) | x64 | Works. Used for daily testing and for the README screenshots. |

## Tested Bluetooth adapters

| Adapter | Driver source | Result |
| --- | --- | --- |
| MediaTek Bluetooth MT7921 (built into a Lenovo laptop) | Windows inbox driver | Works. The phone appears in the device list and connects. |

## Tested phones

| Phone | Pairing and media audio | Result |
| --- | --- | --- |
| Nothing Phone (4a) Pro | Paired in Windows Bluetooth settings; A2DP sink service (`A2DP SNK`) present | Appears in **Audio devices** as `Nothing Phone (4a) Pro`. It is the saved last connected device on the test PC. |

## Not yet tested

These are supported by design, but nobody has recorded a test on this repository yet. Your report is welcome.

| Item | Status |
| --- | --- |
| Windows 10 version 2004 (build 19041) to 22H2 | Supported by design, not tested |
| Windows 11 builds other than 26300 | Supported by design, not tested |
| USB Bluetooth adapters (other brands and chipsets) | Not tested |
| iPhone and other iOS devices | Not tested. iOS does not normally act as an A2DP source to a PC. |
| Other Android phones | Not tested |
| ARM64 devices | Not supported (Audriva is x64 only) |

## Known limitations

- **One audio path:** The PC must be the phone's audio sink. A phone that is playing to earbuds or a speaker will not also play to Audriva.
- **Volume control is conditional:** Audriva changes volume only for sound sessions owned by Audriva. If Windows mixes the phone stream into a shared session, the slider and Mute stay disabled. See the README section "Phone volume limitation".
- **Windows only:** Audriva uses Windows-only APIs and does not run on Linux or macOS.
- **No virtual driver fallback:** If your adapter cannot act as a sink, Audriva does not and will not install a driver to work around it.

## How to share your setup

If your phone, adapter, or Windows build works or fails, please tell us so this page stays useful:

1. Open a [hardware report](https://github.com/6sEvEn-420/Audriva/issues/new?template=hardware_report.yml) for a setup that works or fails, or a [bug report](https://github.com/6sEvEn-420/Audriva/issues/new?template=bug_report.yml) if Audriva misbehaves on your setup.
2. Include these details:
   - Phone model and Android or iOS version
   - Bluetooth adapter name (or PC model if it is built in)
   - Windows edition, version, and build (press `Win+R`, run `winver`)
   - Audriva version
   - What happened, and any message that Audriva showed
3. Do not include your Bluetooth address or other personal data.

We add entries to the tables above after a maintainer confirms the report.
