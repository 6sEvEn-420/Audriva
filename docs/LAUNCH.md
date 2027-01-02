# Launch kit

A small, honest launch works better than posting the same link to five networks. Pick one primary channel, run it well for two weeks, then try the next. Read [POSITIONING.md](POSITIONING.md) first so every post uses the same story.

## Before posting anything

- [ ] Social preview uploaded in GitHub **Settings → General → Social preview** (1280×640, under 1 MB).
- [ ] Landing page at <https://6seven-420.github.io/Audriva/> is live and matches the current release and README.
- [x] Winget status checked; the package is live in winget's public index as 0.6.2, and the README and site reflect the 0.7.0 update in validation.
- [ ] Social preview and README show the same visual identity.
- [ ] A demo clip or GIF is ready. A 30–45 second recording of phone audio mixing with PC audio is more convincing than any paragraph. Show Input gain, Mute and disconnect/reconnect.
- [ ] Current release assets and SHA-256 verified from a clean download.
- [ ] At least one clean-VM install tested for the release being promoted ([clean-VM steps](TESTING.md); volunteers in [#23](https://github.com/6sEvEn-420/Audriva/issues/23)).
- [ ] Hardware reports are open for Windows 10, USB adapters and other phones (#3, #4, #5).
- [ ] A short reply plan for common questions: adapter needs A2DP sink, one phone at a time, x64 only, unsigned exe.
- [ ] Name check and basic trademark search reviewed before printing merchandise or buying a domain.

## Channel plan

Test channels one at a time for two weeks each:

1. **Show HN** — strongest fit for a small native Windows utility with a clear technical angle. Post as a maker, not an advert. Title under 80 characters, no hype.
2. **One or two relevant subreddits** — read each community's self-promotion rules first. r/SideProject, r/Windows11, r/software or a Bluetooth/audio community may fit depending on the post. Post a specific story or a request for testers, not a bare link.
3. **X thread** — use the 3D overview image and demo clip. Keep the link out of the first post; put it in the final reply or profile.
4. **Product Hunt** — only after there is a demo clip, a few real users and a social preview. Tagline at or under 60 characters: `Phone audio, mixed into your PC.`
5. **LinkedIn / portfolio** — publish the technical case study ([CASE_STUDY.md](CASE_STUDY.md)) rather than a generic launch post.

Do not buy ads for a free MIT utility yet; there is no revenue model to pay for acquisition.

## Ready-to-adapt copy

### Show HN

Title: `Show HN: Audriva – play phone audio on your PC without a virtual audio driver`

Body:

> I could already send Bluetooth audio from my laptop to my earbuds, but I wanted the opposite: my phone playing through my PC and mixed with whatever else I had running. Most tutorials pointed to a virtual audio cable, which meant a kernel driver, admin rights, and usually a background service.
>
> Audriva uses the built-in Windows `AudioPlaybackConnection` API instead. It receives A2DP audio from a paired phone and mixes it with PC sound. There is no virtual audio driver, no admin rights, no telemetry, no network access, and the app has zero NuGet dependencies. It is a .NET 10 WinForms app for Windows 10/11 x64.
>
> What works today: phone audio mixes with PC output, Input gain controls the phone stream, Mute, tray controls, auto-reconnect, and a dark mode that is probably more elaborate than a utility needs.
>
> Limits I want to be clear about: your Bluetooth adapter must support A2DP sink, only one phone at a time is supported, it has only been tested on one Windows 11 laptop and one phone so far, and the exe is not code-signed yet. The winget package is listed as `Audriva.Audriva`, though 0.7.0 is still in review there.
>
> Repo and release: https://github.com/6sEvEn-420/Audriva
>
> I am looking for testers with Windows 10, USB Bluetooth adapters and other Android phones, and for feedback on the code and docs.

### Reddit post

Lead with the problem and what you built, then ask for a specific test. Read the subreddit rules before posting and do not cross-post the same text without adapting it.

> I built a small Windows utility to play my phone's audio through my PC without a virtual audio cable. It uses the native Windows audio playback API, so there is no driver, no admin rights, no telemetry and no background service.
>
> It works on my Windows 11 laptop with a Nothing Phone. I am looking for a few people with Windows 10, a USB Bluetooth adapter or another Android phone to try it and tell me what breaks. The adapter must support A2DP sink.
>
> Repo: https://github.com/6sEvEn-420/Audriva

### X thread

1. `Your phone's audio should play through your PC, next to everything else. Most guides tell you to install a virtual audio cable. I built a native Windows app instead.` Attach the 3D overview image or demo clip.
2. `Audriva uses the built-in AudioPlaybackConnection API. No kernel driver. No admin rights. No telemetry. No NuGet packages.`
3. `Phone audio mixes with PC sound, Input gain controls the phone stream, and the tray stays out of your way. Windows 10/11 x64, MIT licensed.`
4. `I need testers with Windows 10, USB Bluetooth adapters and other phones. If your adapter supports A2DP sink, try it and file what happens: [repo link]`

### Product Hunt (later)

- **Tagline:** Phone audio, mixed into your PC.
- **Description:** Audriva is a small Windows app that receives Bluetooth audio from your phone and plays it through your PC alongside PC sound. Native Windows APIs, no virtual audio cable, no admin rights, no telemetry, zero NuGet packages.
- **First comment:** tell the problem, why you did not use a virtual audio cable, what is tested and what is still missing.
- **Gallery:** 3D overview, dark app screenshot, light app screenshot, demo GIF.
- **Launch timing:** Tuesday–Thursday, after a demo and a few real hardware reports exist.

## Links and tracking

Use consistent UTM tags on links you control (not on the GitHub repo URL in every post when a bare link reads better):

- `?utm_source=show_hn&utm_medium=social&utm_campaign=launch_v1`
- `?utm_source=reddit&utm_medium=social&utm_campaign=launch_v1`
- `?utm_source=x&utm_medium=social&utm_campaign=launch_v1`

GitHub counts referrers and outbound clicks only in repository traffic insights, not inside Audriva. Do not add analytics to the app.

## Launch day

- [ ] Release is tagged and assets are present.
- [ ] Demo clip and 3D overview are ready.
- [ ] README quickstart is accurate and winget wording matches reality.
- [ ] Post once on the chosen channel. Reply to comments for the first 2–3 hours.
- [ ] Move bug reports to issues; add confirmed hardware results to `docs/COMPATIBILITY.md`.
- [ ] Snapshot metrics with `scripts/Get-RepoMetrics.ps1` on day 0, 1, 7 and 30 ([METRICS.md](METRICS.md)).
- [ ] Write a short retro: what people asked, what broke, what to fix next.

## Response rules

- Answer the question first; link the docs only after.
- Say what was not tested. Do not promise a feature in a release timeline.
- Ask for Windows build, adapter, phone and version when a report is vague.
- Thank people who test even when it fails; a clear failure is useful data.
- Never argue about whether A2DP sink should be required; it is a hardware/driver boundary.
