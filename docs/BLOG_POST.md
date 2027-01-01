<!--
Draft for dev.to, Hashnode, Medium or a personal blog. Not auto-published from this repository.
Suggested cover image: docs/images/website-hero.png (also mirrored at the raw GitHub URL below).
Update the canonical_url front matter after publishing the first copy.
-->

---
title: "Playing phone audio through a Windows PC without a virtual audio cable"
description: "How I built Audriva: a native Windows Bluetooth audio relay with no virtual audio driver, admin rights, NuGet packages or telemetry."
tags: windows, dotnet, bluetooth, audio
cover_image: https://raw.githubusercontent.com/6sEvEn-420/Audriva/main/docs/images/website-hero.png
---

![Audriva's 3D website: phone audio flows into the Audriva window and out to a speaker](https://raw.githubusercontent.com/6sEvEn-420/Audriva/main/docs/images/how-it-works.png)

Most of my audio lives on my phone: voice notes, videos, music apps that never came to Windows. When I want it to come out of my PC speakers while a game or a call is running, the usual answer is a virtual audio cable. That means a kernel audio driver, usually admin rights, a background service and a pile of configuration. All I wanted was the opposite of "send PC audio to the phone": receive phone audio on the PC, mix it with whatever is already playing and stay out of the way.

So I built [Audriva](https://github.com/6sEvEn-420/Audriva), a small .NET 10 WinForms app that does only that. It is free and open source under MIT, and [version 0.7.0](https://github.com/6sEvEn-420/Audriva/releases/tag/v0.7.0) is out now. This post is about the Windows APIs and audio plumbing behind it, the parts that broke, and what I would tell someone building the same thing.

## What "A2DP sink" means, and why it is the first hurdle

Bluetooth audio has two roles. A source sends audio (a phone, usually) and a sink receives it (headphones, a speaker, or a PC). When people say their Bluetooth adapter "supports Windows audio", they usually mean it works as a source so PC audio can reach a headset. Receiving audio from a phone is the other direction.

Many adapters simply cannot act as an A2DP sink, and no application can change that. Before installing anything, you can check on a paired PC with PowerShell:

```powershell
Get-PnpDevice -ErrorAction SilentlyContinue |
    Where-Object { $_.FriendlyName -like '*A2DP SNK*' } |
    Select-Object Status, FriendlyName
```

An `OK` entry with the phone's name means the sink service is present. The same check with what each outcome means is on the [site](https://6seven-420.github.io/Audriva/#a2dp-check), and the full check is in the [compatibility guide](https://github.com/6sEvEn-420/Audriva/blob/main/docs/COMPATIBILITY.md).

## Let Windows do the receiving: AudioPlaybackConnection

The key API is `Windows.Media.Audio.AudioPlaybackConnection`. It lets an app receive Bluetooth audio that the Windows Bluetooth stack is already handling. Windows does the decoding and plays the audio itself; the app mainly manages discovery, connection state and the device stream.

Discovery uses a `DeviceWatcher` with the selector that the API provides:

```csharp
var watcher = DeviceInformation.CreateWatcher(AudioPlaybackConnection.GetDeviceSelector());
```

Connecting starts with the device id:

```csharp
var connection = AudioPlaybackConnection.TryCreateFromId(selected.Id);

connection.StateChanged += OnConnectionStateChanged;
await connection.StartAsync();

var result = await TimedOperation.RunAsync(
    token => connection.OpenAsync().AsTask(token),
    ConnectionOpenTimeout,   // 12 seconds
    cancellationToken);
```

That is the core of the relay. The rest of the app exists to make those calls dependable and to give the user a way to control the phone stream without touching anything else.

### A stream open should never hang the window

An early version awaited `OpenAsync()` directly. When Windows stalled, the status sat on "Opening audio stream…" forever and `Disconnect` stayed disabled. WinRT calls do not always honour cancellation promptly either.

I added a small helper, `TimedOperation.RunAsync`, that races the operation against a 12-second deadline and the caller's cancellation token. When the deadline wins, it cancels the operation as a best effort, observes any late fault from the abandoned task so it cannot crash the process later, and throws a timeout that the form turns into "Timed out opening stream. Try reconnecting." The connection is then released properly instead of being left half-open. Unexpected disconnects trigger a bounded reconnect with up to five attempts, and a failed attempt never counts as a live stream.

The UI also guards against stale async completions: if a connection was replaced or disconnected while a call was in flight, the late result is ignored.

## The volume problem

Once phone audio reached the PC, I wanted a gain slider and a mute button that affected only the phone stream. Output endpoint master volume and other apps should never change.

`AudioPlaybackConnection` has no per-connection volume property. Windows plays the incoming audio from a system process, so the audio session is not owned by Audriva either. I went looking through the audio sessions on the machine while a phone was connected.

That is when I noticed a hidden capture endpoint that Windows creates for the A2DP sink input. Device Manager and normal endpoint enumeration do not show it, but it appears in the capture device registry and in Core Audio. Its name looks like `Microphone (Nothing Phone (4a) Pro A2DP SNK)`, and the same phone gets a render session named after it.

The app now:

1. Reads the active capture endpoints from the registry (read-only).
2. Matches the connected phone name strictly to the endpoint's "A2DP SNK" name.
3. Activates the endpoint's volume interface through Core Audio COM and uses its input level for Input gain.

The strict match matters. A naive `Contains("Pixel")` would match "Pixel 8", "Alice's Pixel" or a different endpoint that happens to mention the same word. The matcher requires the phone name to sit inside parentheses, followed by whitespace and the `A2DP` marker:

```csharp
var before = sessionDisplayName.AsSpan(0, at).TrimEnd();
var after = sessionDisplayName.AsSpan(at + name.Length);
var opensHere = before.IsEmpty || before[^1] is '(' or '（';

if (opensHere && after.Length > 0 && char.IsWhiteSpace(after[0]) &&
    after.TrimStart().StartsWith("A2DP", StringComparison.OrdinalIgnoreCase))
{
    return true;
}
```

The Core Audio interfaces are declared by hand as flat `IUnknown` vtables in native order. .NET's COM interop can get the layout wrong when one audio interface inherits from another, so declaring each interface flat with explicit slots avoided a class of marshaling bugs. There are no NuGet dependencies here; the whole controller is plain C# and `ComImport` declarations.

### The 90% ceiling

Slider 100% does not set the Windows capture level to 100%. It maps to 90%:

```csharp
private const float CaptureInputGainCeiling = 0.9f;
// slider 0..1 -> capture scalar
var level = Math.Clamp(gain, 0f, 1f) * CaptureInputGainCeiling;
```

On my test machine that ceiling left a little headroom that reduced distortion, clipping and static from the incoming stream. The control resets to 90% of the Windows capture level when a connection starts, then the slider drives it from there. The matching render session stays at 100% while the capture endpoint is in use, and Mute mutes that session.

If the capture endpoint is missing or fails, the controller falls back to scanning active render sessions for the phone's strict-matched stream and adjusting it with `ISimpleAudioVolume`. If neither is found, the slider and Mute button stay disabled rather than guessing. Expired sessions and mixed-process sessions are skipped. Output endpoint master volume is never touched.

Polling only runs while connected: about every 1.5 seconds when a control is available, and every 5 seconds while waiting for the phone stream to appear.

## Accessibility: a custom slider has no built-in slider pattern

The Input gain control is an owner-drawn WinForms slider. It looked right, but WinForms had no idea it was a slider, and screen readers mostly saw a generic custom control. Adding an accessible name alone was not enough: the control needs to expose the right role, value and patterns.

I implemented `IRawElementProviderSimple`, `IRangeValueProvider` and `IValueProvider` on the slider and answered UI Automation's `WM_GETOBJECT` request directly:

```csharp
if (m.Msg == WmGetObject &&
    m.LParam == new IntPtr(AutomationInteropProvider.RootObjectId))
{
    m.Result = AutomationInteropProvider.ReturnRawElementProvider(
        Handle, m.WParam, m.LParam, this);
    return;
}
```

Now UI Automation clients see a Slider named "Input gain" with:

- a range of 0–100, small change 1, large change 10;
- `Value` text such as `35%` or `35% (muted)`;
- `ItemStatus` set to `Muted` when muted;
- read-only while the control is disabled, plus HelpText explaining why;
- notifications when the value, mute state, enabled state or focus changes.

An MSAA fallback reports the same role and value to older screen readers. The connection and audio status labels expose explicit names (`Connection status: …`, `Audio status: …`), and the Mute button switches its accessible name between `Mute phone stream` and `Unmute phone stream`.

The provider uses the `UIAutomationProvider` and `UIAutomationTypes` assemblies that ship with the .NET Desktop Runtime through a framework reference, so no package was added. I tested it by driving the running app with a PowerShell UI Automation client: disabled state, setting a value, muted value text, item status and button names all read back correctly. A manual spoken-output pass with Narrator or NVDA is still on the volunteer QA checklist, which is exactly the kind of thing this project needs outside testers for.

## Remembering Input gain without making it the default

The slider resets to 100% on every connection by default. That is predictable, but if you use the same phone every day, re-adjusting it gets old.

Version 0.7.0 adds an opt-in tray option, **Remember input gain per phone**. It is off by default. When enabled, the app saves one integer percentage per phone under `HKCU\Software\Audriva\InputGainLevels` and restores it once Windows exposes the phone's audio stream on the next connection.

Two small decisions there:

- The registry value name is the SHA-256 hex digest of the trimmed, upper-cased device id, so the registry does not keep another copy of the raw Bluetooth device id.
- Turning the option off deletes the saved-levels subkey and returns to the default reset behaviour. Mute is never remembered.

Registry problems are swallowed. A missing or locked settings key must never stop audio from flowing.

## What I deliberately did not add

A few constraints shaped the code more than any feature:

- **No virtual audio driver, admin rights or background service.** It installs under `%LOCALAPPDATA%\Programs\Audriva` for the current user.
- **No telemetry, network code or log files.** Settings live in a handful of `HKCU\Software\Audriva` values, and the app caches its notification icon under `%LOCALAPPDATA%\Audriva\NotificationIcon.png`.
- **No NuGet packages.** Everything is in the .NET 10 desktop runtime and the Windows SDK projections.
- **One phone at a time.** It is a relay, not a general-purpose mixer.

I also built a new website for it at [6seven-420.github.io/Audriva](https://6seven-420.github.io/Audriva/) with a live WebGL2 stage: an analytically ray-traced ringed planet behind a phone, the Audriva window, a speaker and animated signal ribbons. It has a live Signal lab that uses the same 90% capture mapping described above, plus a poster fallback for phones and a still frame under reduced-motion settings.

## What is still missing

Audriva is tested on one setup: Windows 11 build 26300, a MediaTek MT7921 Bluetooth adapter and a Nothing Phone (4a) Pro. That is not enough to tell you it will work on your PC. Windows 10, USB Bluetooth adapters and other Android phones are still open compatibility tests.

The executable is also unsigned, so SmartScreen will warn on first run; the SHA-256 file in the release lets you verify it first. The app is now listed in winget as `Audriva.Audriva`, but code signing is still a trust problem that code alone will not solve.

## Try it, or help test it

- Website: [6seven-420.github.io/Audriva](https://6seven-420.github.io/Audriva/)
- Download and release notes: [github.com/6sEvEn-420/Audriva/releases](https://github.com/6sEvEn-420/Audriva/releases)
- Source and architecture notes: [github.com/6sEvEn-420/Audriva](https://github.com/6sEvEn-420/Audriva)
- Testers wanted (a clean Windows VM check needs no Bluetooth hardware): [issue #23](https://github.com/6sEvEn-420/Audriva/issues/23)

If you have an A2DP sink adapter and a phone, a test report is more useful than a star. If you are building something similar, the Windows `AudioPlaybackConnection` API is the part to read first; the [architecture notes](https://github.com/6sEvEn-420/Audriva/blob/main/docs/ARCHITECTURE.md) list the rest of the moving parts.
