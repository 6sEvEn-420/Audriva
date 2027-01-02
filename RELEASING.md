# Releasing Audriva

How to publish a new Audriva version. Go through the steps in order. The release workflow builds and uploads everything; you update the version, write the notes, and push a tag.

Releases come from `main` only. If you are not a maintainer, you can skip this page.

## How a release works

1. Update the version numbers and `CHANGELOG.md` in one commit.
2. Create an annotated tag named `vX.Y.Z` (for example `v0.5.0`) and push it.
3. The `Release` workflow ([.github/workflows/release.yml](.github/workflows/release.yml)) runs on any `v*` tag. First it checks that the tag matches `<Version>` in `Audriva.csproj` and `$appVersion` in `Install-Audriva.ps1`. Then it builds, runs `Test-Quality.ps1` and `Test-StaticQuality.py`, publishes with `Build-Release.ps1`, and creates a GitHub Release with the matching `CHANGELOG.md` section as notes and these assets:
   - `Audriva-X.Y.Z.zip` (all six files below in one archive)
   - `Audriva.exe`
   - `Audriva.exe.sha256`
   - `Install-Audriva.ps1`
   - `Install-Audriva.ps1.sha256`
   - `Uninstall-Audriva.ps1`
   - `Uninstall-Audriva.ps1.sha256`
4. Check the result on the Releases page.

The `CI` workflow ([.github/workflows/ci.yml](.github/workflows/ci.yml)) should be green on `main` before you tag.

## Version rules

Audriva uses three-part versions: `MAJOR.MINOR.PATCH`.

- **PATCH** (for example 0.4.0 → 0.4.1): bug fixes only.
- **MINOR** (for example 0.4.0 → 0.5.0): new features, same settings and behavior.
- **MAJOR** (1.0.0): the first stable release. Before 1.0.0, breaking changes go in a MINOR bump.

The tag is the version with a `v` in front: version `0.5.0` becomes tag `v0.5.0`.

## Step 1 — Update the version

Change the version everywhere below. They all need to match. `Test-Quality.ps1` and `Test-StaticQuality.py` name each file that does not; `docs/COMPATIBILITY.md` and `packaging/winget/` are not checked.

| File | What to change |
| --- | --- |
| `src/Audriva/Audriva.csproj` | `<Version>`, `<AssemblyVersion>` (four parts, ending in `.0`), `<FileVersion>` (four parts, ending in `.0`) |
| `Install-Audriva.ps1` | `$appVersion = 'X.Y.Z'` |
| `README.md` | The version badge (`version-X.Y.Z`) and the sentence "**X.Y.Z** is the latest tagged release." |
| `SECURITY.md` | The supported versions table (`X.Y.Z` = Yes, `< X.Y.Z` = No) |
| `docs/QA-CHECKLIST.md` | The title line `# Audriva X.Y.Z — QA and release checklist` |
| `docs/COMPATIBILITY.md` | The line "last checked on … with **Audriva X.Y.Z**" when you re-test hardware |
| `Test-Quality.ps1` | The version check `Version metadata is X.Y.Z` |
| `Test-StaticQuality.py` | The version check `Version metadata is X.Y.Z` (update both places) |
| `.github/ISSUE_TEMPLATE/bug_report.yml`, `hardware_report.yml`, `test_report.yml` | The `version` field placeholder |
| `packaging/winget/` | A new `manifests/a/Audriva/Audriva/X.Y.Z/` folder (see [Winget manifest and submission](#winget-manifest-and-submission)) |

Do not change the version of an already published release. If a published release is broken, cut a new PATCH version instead.

## Step 2 — Write the changelog

1. In `CHANGELOG.md`, move the items under `## Unreleased` into a new section at the top:
   ```markdown
   ## X.Y.Z — Short title

   ### Added
   - ...
   ```
2. Keep `## Unreleased` at the top for the next cycle, with an empty `### Added` placeholder or no items.
3. Match the style of the existing entries: what changed and why it matters to users.
4. If the static check counts changed, update the numbers in `README.md`, `CONTRIBUTING.md`, and `docs/QA-CHECKLIST.md`.

## Step 3 — Verify locally

Run these on Windows with the .NET 10 SDK. All must pass:

```powershell
# Build with 0 warnings and 0 errors
dotnet build Audriva.sln -c Release

# 99 static checks plus the unit tests (reported as check 100), then publish artifacts\win-x64\Audriva.exe and the three .sha256 files
.\Test-Quality.ps1 -Build

# Automated install, upgrade, safety and uninstall integration tests (31 checks, isolated sandbox)
.\Test-Installer.ps1

# Cross-platform Python static checks (112 checks, Python 3.9+)
python .\Test-StaticQuality.py
```

If you changed audio, Bluetooth, tray or window code, work through the matching items in [docs/QA-CHECKLIST.md](docs/QA-CHECKLIST.md) on real hardware. Say in the commit message what you tested and what you could not test.

## Step 4 — Commit and tag

```powershell
git switch main
git pull
git status                      # must be clean

git add -A
git commit -m "Release vX.Y.Z"

git tag -a vX.Y.Z -m "Audriva X.Y.Z"
git push origin main
git push origin vX.Y.Z
```

Use an annotated tag (`-a`), not a lightweight tag. Push `main` first, then the tag, so the Release workflow runs on a commit CI already knows about.

## Step 5 — Watch the Release workflow

Open the [Actions page](https://github.com/6sEvEn-420/Audriva/actions) and wait for the `Release` run for `vX.Y.Z`. With the GitHub CLI:

```powershell
gh run list -R 6sEvEn-420/Audriva
gh run watch <run-id> -R 6sEvEn-420/Audriva --exit-status
```

If the run fails, read the failed step with `gh run view <run-id> --log-failed`. Fix the cause on `main`, then see [If the workflow fails](#if-the-workflow-fails).

## Step 6 — Check the release notes

The workflow fills the release notes from the `## X.Y.Z` section of `CHANGELOG.md` (without the heading line) and adds a short download footer. Check the release page and edit the notes if the wording is off:

```powershell
gh release view vX.Y.Z -R 6sEvEn-420/Audriva
```

You can also edit in the browser: Releases → **Audriva X.Y.Z** → Edit. For a bigger rewrite, save the text to `notes.md` and run:

```powershell
gh release edit vX.Y.Z -R 6sEvEn-420/Audriva --notes-file notes.md
Remove-Item notes.md
```

Keep the file in UTF-8 without a byte order mark (`Set-Content -Encoding utf8NoBOM notes.md` in PowerShell 7, or `[System.IO.File]::WriteAllText("$PWD\notes.md", $text, [System.Text.UTF8Encoding]::new($false))` in Windows PowerShell 5.1) so characters such as `→` and `·` survive.

## Step 7 — Check the release

Open the [Releases page](https://github.com/6sEvEn-420/Audriva/releases) and confirm:

- Title is `Audriva X.Y.Z`, tag is `vX.Y.Z`, and it is not a draft or pre-release.
- Assets are `Audriva-X.Y.Z.zip` plus `Audriva.exe`, `Audriva.exe.sha256`, `Install-Audriva.ps1`, `Install-Audriva.ps1.sha256`, `Uninstall-Audriva.ps1` and `Uninstall-Audriva.ps1.sha256`. Extract the zip and confirm it contains exactly those six files at the top level.
- The notes read correctly.

Then check the hashes. Download the assets and compare:

```powershell
Get-FileHash .\Audriva.exe -Algorithm SHA256
Get-Content .\Audriva.exe.sha256
Get-FileHash .\Install-Audriva.ps1 -Algorithm SHA256
Get-Content .\Install-Audriva.ps1.sha256
Get-FileHash .\Uninstall-Audriva.ps1 -Algorithm SHA256
Get-Content .\Uninstall-Audriva.ps1.sha256
```

Each hash must match its `.sha256` file (letter case does not matter). Also install the release on a clean Windows PC or VM once per MINOR version: extract `Audriva-X.Y.Z.zip` to one folder and run `.\Install-Audriva.ps1` (it finds `Audriva.exe` next to it), start Audriva, and connect a phone. Record the VM/PC details and result in the release notes or [docs/QA-CHECKLIST.md](docs/QA-CHECKLIST.md).

## Code signing

Release builds are currently unsigned, so Windows SmartScreen warns on first run. Signing is a priority for wider distribution, not a blocker for source contributors.

Options, in order of fit for this project:

1. **SignPath Foundation** — free code signing for OSI-licensed open source projects. The certificate is issued to SignPath Foundation and the build runs through SignPath.io. Read [their terms](https://signpath.org/terms.html) before applying. The project must be actively maintained, already released, and describe what it does on the download page. It also needs a signing policy on the project home page and MFA for maintainers. New projects with little public use may need a few months of history first; acceptance is discretionary. Apply at https://signpath.org/apply.
2. **A purchased OV/EV code-signing certificate** — store the key in a hardware token or cloud HSM; never commit it or paste it into Actions. Add the signing step before hashing in the release workflow, then verify with `Get-AuthenticodeSignature .\Audriva.exe`.
3. **Stay unsigned for now** — keep the SHA-256 check and SmartScreen instructions current, and say clearly in launch posts that the exe is unsigned.

When a signed build exists, the release workflow should sign `Audriva.exe` before `Audriva.exe.sha256` is generated. Update the README install and FAQ text, the `SmartScreen` troubleshooting row, and the release checklist in the same change. Add a line to the README saying how the release is signed and how to verify it.

## Winget manifest and submission

The winget manifest lives in `packaging/winget/manifests/a/Audriva/Audriva/<version>/` and the same folder is submitted to [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs).

After the release is published, add a folder for the new version with three files (copy the previous version and change the values):

- `Audriva.Audriva.yaml`: `PackageVersion`.
- `Audriva.Audriva.installer.yaml`: `PackageVersion`, `InstallerUrl` (the new release tag) and `InstallerSha256`. Get the hash with `winget hash .\Audriva.exe`, or copy it from the downloaded `Audriva.exe.sha256`.
- `Audriva.Audriva.locale.en-US.yaml`: `PackageVersion` and `ReleaseNotesUrl`.

Then validate the folder and commit:

```powershell
winget validate --manifest .\packaging\winget\manifests\a\Audriva\Audriva\X.Y.Z
```

To submit the manifest, open a pull request to `microsoft/winget-pkgs` with the folder copied to `manifests/a/Audriva/Audriva/X.Y.Z/`. Title a new package `New package: Audriva.Audriva version X.Y.Z`; once the package is in the repository, title later version PRs `Update: Audriva.Audriva version X.Y.Z`. For a first-time contribution, reply to the CLA bot on the pull request or sign through the link it posts; merging stays blocked until Microsoft's Contributor License Agreement is accepted. `Audriva` is a working name, so the `Audriva.Audriva` identifier is not an official publisher prefix: winget moderation may ask you to rename the identifier or pick a publisher before the first submission is merged. If that happens, update the manifests, the README winget command and the open submission together.

## If the workflow fails

Nothing is published when a step fails before `Create GitHub Release and attach assets`. To retry:

```powershell
git push --delete origin vX.Y.Z   # remove the tag on GitHub
git tag -d vX.Y.Z                 # remove the local tag
# fix the problem on main, commit and push
git tag -a vX.Y.Z -m "Audriva X.Y.Z"
git push origin vX.Y.Z
```

If the release was created but the notes are wrong, edit the notes in place (see [Step 6](#step-6--check-the-release-notes)) and leave the tag alone. If the assets or the binary are wrong, fix the problem on `main`, tell users in a new PATCH release, and do not move the old tag. A moved tag breaks the link between the tag and the binary people already downloaded.

## Manual release (only if Actions is unavailable)

Run the same steps the workflow runs, from a clean checkout of the tagged commit:

```powershell
.\Test-Quality.ps1 -Build
gh release create vX.Y.Z `
  artifacts/win-x64/Audriva-X.Y.Z.zip `
  artifacts/win-x64/Audriva.exe `
  artifacts/win-x64/Audriva.exe.sha256 `
  Install-Audriva.ps1 `
  artifacts/win-x64/Install-Audriva.ps1.sha256 `
  Uninstall-Audriva.ps1 `
  artifacts/win-x64/Uninstall-Audriva.ps1.sha256 `
  --title "Audriva X.Y.Z" `
  --notes-file notes.md `
  --verify-tag
```

## After the release

- Keep `docs/images/social-preview.png` in step with the README visual: Settings → General → Social preview → Edit → Upload an image (1280×640, under 1 MB). GitHub has no API for this setting.
- Run `.\scripts\Get-RepoMetrics.ps1` and record the snapshot in [docs/METRICS.md](docs/METRICS.md). Do not add in-app analytics or telemetry.
- Confirm CodeQL and Dependabot have no open alerts: Security → Code scanning and Dependabot.
- Check that the README compatibility table and known limitations still match what was actually tested.

## Checklist

- [ ] Version updated in all files in the table
- [ ] `CHANGELOG.md` has the `X.Y.Z` section and a fresh `Unreleased` heading
- [ ] `dotnet build Audriva.sln -c Release` passes with 0 warnings
- [ ] `.\Test-Quality.ps1 -Build` passes (99 static checks plus the unit tests, reported as 100/100), `Audriva.exe` produced
- [ ] `.\Test-Installer.ps1` passes (31/31)
- [ ] `python .\Test-StaticQuality.py` passes (112/112)
- [ ] Hardware checks done or the gap is stated in the commit message
- [ ] Commit `Release vX.Y.Z` pushed to `main`
- [ ] Annotated tag `vX.Y.Z` pushed
- [ ] `Release` workflow passed (tag matches the project and installer version)
- [ ] Release notes from the changelog section read correctly
- [ ] Assets present (`Audriva-X.Y.Z.zip` and the six individual files) and every `.sha256` file matches its download
- [ ] Winget manifest for `X.Y.Z` added, validated and submitted to `microsoft/winget-pkgs`
- [ ] Installer tested on a clean Windows PC or VM, with the result recorded
- [ ] Signing status checked: signed and verified with `Get-AuthenticodeSignature`, or the unsigned gap stated in the notes
- [ ] Social preview uploaded if the visual changed
- [ ] Metrics snapshot recorded with `.\scripts\Get-RepoMetrics.ps1`
