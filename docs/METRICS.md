# Repo metrics without telemetry

Audriva has no telemetry and no network code. We measure reach with public GitHub signals instead.

## North Star proxy

Audriva's real goal is: **people get phone audio working on their PC.**

Without in-app analytics, use two proxies together:

1. **Verified hardware setups** in [COMPATIBILITY.md](COMPATIBILITY.md) (confirmed reports only).
2. **Release downloads** from GitHub Releases (`download_count` on each asset).

One number without the other is easy to misread: downloads can come from mirrors or updates, and one tester can file several reports. Track both.

## Input metrics

| Metric | Why it matters |
| --- | --- |
| Verified setups | Shows the app works beyond the test laptop |
| Outside merged PRs and distinct outside authors | Shows contributor growth, not just stars |
| Open good-first and help-wanted issues | Shows whether there is a clear way in for new people |
| Latest and total release downloads | Proxy for interest and upgrades |
| Stars, forks, watchers | Lightweight awareness signals; do not optimize for these |
| Time to first response and first review | Predicts whether new contributors come back |
| Hardware reports opened vs confirmed | Shows whether the hardware loop is working |

GitHub Insights (Traffic) also shows clones, views and referrers. It requires repository write access; `scripts/Get-RepoMetrics.ps1` does not call private traffic endpoints.

## Weekly snapshot

Run the script from the repository root:

```powershell
.\scripts\Get-RepoMetrics.ps1
```

For JSON instead of a Markdown table, add `-AsJson`. Set `GITHUB_TOKEN` in the environment to avoid the low anonymous API limit. The token is only sent to `api.github.com`; the script writes nothing to disk.

Copy the result into a local notes file or add a row here. Never add telemetry to the app.

| Date (UTC) | Latest release | Latest downloads | Total downloads | Verified setups | Outside merged PRs | Open good-first | Stars | Notes |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 2026-12-29 | v0.6.2 | 13 | 57 | 1 | 1 | 8 | 1 | Baseline before launch |
| 2026-12-30 | v0.7.0 | 9 | 73 | 1 | 2 | 7 | 1 | After v0.7.0, 3D site and PR #24; before any launch post |
| 2026-12-31 | v0.7.0 | 16 | 82 | 1 | 5 | 6 | 1 | PRs #26–#28 merged, advanced issues #29–#32 opened, A2DP check live; still before any launch post |

Fill rows from the script output and confirmed compatibility reports. Record the first snapshot before any launch post so day 1, 7 and 30 changes are easy to compare. The baseline row was taken on 2026-12-29 UTC; the 2026-12-30 row is the first post-0.7.0 snapshot, taken before any launch post. The script also reported 13 open issues, 0 open pull requests, 2 forks and 2 outside authors with merged PRs (Nitjsefnie and sapeya-dev). The 2026-12-31 snapshot reported 14 open issues, 0 open pull requests, 3 forks, 6 open good-first issues, 5 open help-wanted issues, 4 open hardware-test issues, and 3 outside authors with merged PRs (Michelle632, Nitjsefnie and sapeya-dev).

## First 30 days after launch

Suggested goals, not promises:

- 3 more verified setups across Windows 10, a USB Bluetooth adapter and another Android phone.
- Winget package listed and the README install line updated.
- One launch post with a demo clip, answered for the first 2-3 hours.
- At least one new outside contributor merged, and every first-time contributor answered within two days.
- A signed release path chosen (certificate or SignPath application) or a clear decision to wait.

Review the table weekly. If downloads grow but verified setups do not, ask testers for hardware reports. If hardware reports grow but contributors do not, check response times and the good-first issue pool.
