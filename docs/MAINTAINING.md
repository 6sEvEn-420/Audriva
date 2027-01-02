# Maintaining Audriva

How issues, pull requests, access and releases are handled. For the release mechanics see [RELEASING.md](../RELEASING.md). For the public story see [POSITIONING.md](POSITIONING.md).

## Response targets

- First reply to a new issue or pull request: **within 2 days**.
- First review on a pull request: **within 2 days** after checks run.
- If you cannot review yet, say when you can. Don't leave a contributor guessing.

## Triage

1. Thank the reporter and ask for anything missing (Windows build, adapter, phone, version).
2. Add labels: `bug`, `enhancement`, `documentation`, `needs hardware test`, `testing`, `good first issue`, `help wanted` or `advanced` (larger task that needs design, careful testing and review).
3. If a report needs hardware, point to the [hardware report form](https://github.com/6sEvEn-420/Audriva/issues/new?template=hardware_report.yml) and the matching open issue (#3, #4, #5). Clean-VM and feature results arrive through the [test report form](https://github.com/6sEvEn-420/Audriva/issues/new?template=test_report.yml) and the pinned [testers issue #23](https://github.com/6sEvEn-420/Audriva/issues/23); confirm them, record clean-VM results in [QA-CHECKLIST.md](QA-CHECKLIST.md), and add testers to [CONTRIBUTORS.md](../CONTRIBUTORS.md) when they want credit.
4. Reproduce when possible. Move confirmed results into [COMPATIBILITY.md](COMPATIBILITY.md) with edition/build, adapter, phone and Audriva version. Never add a row from an unconfirmed guess.

## Good-first issues

A good first issue has:

- one concrete outcome;
- exact file paths or commands;
- a clear done condition;
- no need for Bluetooth hardware;
- a check the contributor can run (`.\Test-Quality.ps1` or `python .\Test-StaticQuality.py`).

Keep 5–8 open at a time. When someone comments to claim one, reply within a day and do not solve it yourself while it is claimed. If a claim is inactive for 14 days, ask if they still want it; after another 14 days without a reply, reopen it for someone else.

Credit merged work in [CONTRIBUTORS.md](../CONTRIBUTORS.md), release notes and the PR thread.

## Pull request review

Use short, labelled comments so the author knows what is required:

- `praise:` something done well
- `issue:` must change before merge
- `suggestion:` worth considering
- `nitpick:` optional polish
- `question:` asking for context

Review in this order: correctness, tests/evidence, safety invariants in [ARCHITECTURE.md](ARCHITECTURE.md) and [SECURITY.md](../SECURITY.md), docs, style. For docs-only PRs, check links and wording; do not demand unrelated code changes.

Squash-merge to keep one clean commit per PR and preserve the author. If a PR changes behavior, make sure its docs/changelog update is included. For contributor PRs from forks, approve the workflow runs when you trust the change is safe to test, then wait for CI and CodeQL before merging.

## Access and branch protection

- Owner account is the only **Admin**.
- `main` is protected: force pushes and deletions are blocked; CI (`Build, test and package`) and CodeQL (`Analyze (csharp)`, `Analyze (actions)`) must pass.
- Pull requests need one approving review for non-admin collaborators; admins can merge releases when needed.
- **Write** access is for trusted, repeat contributors only. Most contributors should work from a fork and open a pull request. Remove access when it is no longer needed.
- Never share GitHub tokens, PATs, signing keys or recovery codes in issues or templates.
- Security reports go through private vulnerability reporting; do not discuss them in public issues.

## Release rhythm

- Cut a PATCH for fixes, a MINOR for features or user-visible changes, and a MAJOR only at 1.0.
- Before tagging, run the full [RELEASING.md](../RELEASING.md) checklist and record what was tested on real hardware.
- After release, upload the social preview if it changed (GitHub Settings → General → Social preview), check the live asset hash, and take a metrics snapshot with `scripts/Get-RepoMetrics.ps1`.
- The landing page in `site/` deploys to GitHub Pages through `.github/workflows/pages.yml` on pushes to `main` that touch `site/`. It is a static 3D site: the WebGL2 stage lives in `site/scene.js`, the vendored Three.js bundle in `site/vendor/three.min.js` (rebuild steps are in `site/vendor/README.txt`), and fonts are self-hosted. It must keep working without WebGL, below 1024 px, with JavaScript disabled and under reduced motion. Review it when install steps, release facts or tester links change. See the site section of [QA-CHECKLIST.md](QA-CHECKLIST.md) for the release checks.
- Take a metrics snapshot weekly and write one line in [METRICS.md](METRICS.md). Review the roadmap monthly.

## Launch cadence

Use [LAUNCH.md](LAUNCH.md) when there is a new release and demo clip to share. One channel at a time; respond to comments; route feedback into issues. Do not buy ads for a free MIT app.

## Pending external work

These need accounts, hardware or certificates and cannot be finished by editing the repo:

- Winget update review on [PR #524561](https://github.com/microsoft/winget-pkgs/pull/524561) (the package itself merged in [#519988](https://github.com/microsoft/winget-pkgs/pull/519988) and winget's public index now serves 0.6.2).
- Code signing: apply to [SignPath Foundation](https://signpath.org/apply) once the project has a little more public use, or use a certificate. Read [RELEASING.md](../RELEASING.md#code-signing) for the exact checks.
- Additional hardware reports for #3, #4 and #5.
- Clean Windows VM install test for each minor release; volunteers are invited in [testers issue #23](https://github.com/6sEvEn-420/Audriva/issues/23) with steps in [TESTING.md](TESTING.md).
- Trademark screening for the working name **Audriva** before commercial use; similar marks exist in audio/software categories.

## What not to do

- Do not add telemetry, crash reporting, analytics, network calls or log files to the app.
- Do not weaken checks or skip tests to merge a PR.
- Do not grant Admin or Maintain to outside contributors.
- Do not close a good-first issue by solving it after someone has claimed it.
- Do not promise hard dates or features that are not in the release.
