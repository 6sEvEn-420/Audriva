# Releasing Audriva

This page explains how to publish a new Audriva version. Follow the steps in order. The release workflow does the build and upload for you; you only change versions, write notes, and push a tag.

Releases are made from `main` only. If you are not a maintainer, you do not need this page.

## How a release works

1. You update the version numbers and `CHANGELOG.md` in one commit.
2. You create an annotated tag named `vX.Y.Z` (for example `v0.5.0`) and push it.
3. The `Release` workflow ([.github/workflows/release.yml](.github/workflows/release.yml)) runs on any `v*` tag. It first checks that the tag matches the `<Version>` in `Audriva.csproj` and `$appVersion` in `Install-Audriva.ps1`. Then it builds with 0 warnings, runs `Test-Quality.ps1` and `Test-StaticQuality.py`, publishes with `Build-Release.ps1`, and creates a GitHub Release with the matching `CHANGELOG.md` section as the notes and these assets:
   - `Audriva.exe`
   - `Audriva.exe.sha256`
   - `Install-Audriva.ps1`
   - `Uninstall-Audriva.ps1`
4. You check the result on the Releases page.

The `CI` workflow ([.github/workflows/ci.yml](.github/workflows/ci.yml)) must be green on `main` before you tag.

## Version rules

Audriva uses three-part versions: `MAJOR.MINOR.PATCH`.

- **PATCH** (for example 0.4.0 → 0.4.1): bug fixes only.
- **MINOR** (for example 0.4.0 → 0.5.0): new features, same settings and behavior.
- **MAJOR** (1.0.0): the first stable release. Before 1.0.0, breaking changes go in a MINOR bump.

The tag is the version with a `v` in front: version `0.5.0` becomes tag `v0.5.0`.

## Step 1 — Update the version

Change the version in every place below. Keep them all the same.

| File | What to change |
| --- | --- |
| `src/Audriva/Audriva.csproj` | `<Version>`, `<AssemblyVersion>` (four parts, ending in `.0`), `<FileVersion>` (four parts, ending in `.0`) |
| `Install-Audriva.ps1` | `$appVersion = 'X.Y.Z'` |
| `README.md` | The version badge (`version-X.Y.Z`) and the sentence "**X.Y.Z** is the latest tagged release." |
| `SECURITY.md` | The supported-versions table (`X.Y.Z` = Yes, `< X.Y.Z` = No) |
| `docs/QA-CHECKLIST.md` | The title line `# Audriva X.Y.Z — QA and release checklist` |
| `docs/COMPATIBILITY.md` | The line "last checked on … with **Audriva X.Y.Z**" when you re-test hardware |
| `Test-Quality.ps1` | The version check `Version metadata is X.Y.Z` |
| `Test-StaticQuality.py` | The version check `Version metadata is X.Y.Z` (update it in both places) |
| `.github/ISSUE_TEMPLATE/bug_report.yml` | The `version` field placeholder |
| `packaging/winget/` | A new `manifests/a/Audriva/Audriva/X.Y.Z/` folder (see [Winget manifest](#winget-manifest)) |

Do not change the version of a release that is already published. If a published release is broken, release a new PATCH version instead.

## Step 2 — Write the changelog

1. In `CHANGELOG.md`, move the items under `## Unreleased` into a new section at the top:
   ```markdown
   ## X.Y.Z — Short title

   ### Added
   - ...
   ```
2. Keep `## Unreleased` at the top for the next cycle, with an empty `### Added` placeholder or no items.
3. Write in the same style as the existing entries: what changed and why it matters to users.
4. If the static check counts changed, update the numbers in `README.md`, `CONTRIBUTING.md`, and `docs/QA-CHECKLIST.md`.

## Step 3 — Verify locally

Run these on Windows with the .NET 10 SDK. All must pass:

```powershell
# Build with 0 warnings and 0 errors
dotnet build Audriva.sln -c Release

# 80 static checks plus the 4 IPC tests (reported as check 81), then publish artifacts\win-x64\Audriva.exe and .sha256
.\Test-Quality.ps1 -Build

# Cross-platform Python static checks (82 checks, Python 3.9+)
python .\Test-StaticQuality.py
```

If you changed audio, Bluetooth, tray, or window code, walk through the matching items in [docs/QA-CHECKLIST.md](docs/QA-CHECKLIST.md) on real hardware. Say in the commit message what you tested and what you could not test.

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

Use an annotated tag (`-a`), not a lightweight tag. Push `main` first, then the tag. This way the Release workflow runs on a commit that CI already knows.

## Step 5 — Watch the Release workflow

Open the [Actions page](https://github.com/6sEvEn-420/Audriva/actions) and wait for the `Release` run for tag `vX.Y.Z` to finish. With the GitHub CLI:

```powershell
gh run list -R 6sEvEn-420/Audriva
gh run watch <run-id> -R 6sEvEn-420/Audriva --exit-status
```

If the run fails, read the failed step with `gh run view <run-id> --log-failed`. Fix the cause on `main`, then see [If the workflow fails](#if-the-workflow-fails).

## Step 6 — Check the release notes

The workflow fills the release notes from the `## X.Y.Z` section of `CHANGELOG.md` (without the heading line) and adds a short download footer. Look at the release page and edit the notes if the wording needs a fix:

```powershell
gh release view vX.Y.Z -R 6sEvEn-420/Audriva
```

You can edit in the browser: Releases → **Audriva X.Y.Z** → Edit. For a larger rewrite, save the text to `notes.md` and run:

```powershell
gh release edit vX.Y.Z -R 6sEvEn-420/Audriva --notes-file notes.md
Remove-Item notes.md
```

Keep the file in UTF-8 without a byte order mark (`Set-Content -Encoding utf8NoBOM notes.md` in PowerShell 7, or `[System.IO.File]::WriteAllText("$PWD\notes.md", $text, [System.Text.UTF8Encoding]::new($false))` in Windows PowerShell 5.1) so characters such as `→` and `·` survive.

## Step 7 — Check the release

Open the [Releases page](https://github.com/6sEvEn-420/Audriva/releases) and confirm:

- Title is `Audriva X.Y.Z`, tag is `vX.Y.Z`, and it is not a draft or pre-release.
- Assets are `Audriva.exe`, `Audriva.exe.sha256`, `Install-Audriva.ps1` and `Uninstall-Audriva.ps1`.
- The notes read correctly.

Then check the hash. Download both assets and compare:

```powershell
Get-FileHash .\Audriva.exe -Algorithm SHA256
Get-Content .\Audriva.exe.sha256
```

Both hashes must match (letter case does not matter). Also install the release on a clean Windows PC or VM once per MINOR version: put the release files in one folder, run `.\Install-Audriva.ps1` (it finds `Audriva.exe` next to it), start Audriva, and connect a phone.

## Winget manifest

The winget manifest lives in `packaging/winget/manifests/a/Audriva/Audriva/<version>/`. It is not submitted to [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs) by this repository.

After the release is published, add a folder for the new version with three files (copy the previous version and change the values):

- `Audriva.Audriva.yaml`: `PackageVersion`.
- `Audriva.Audriva.installer.yaml`: `PackageVersion`, `InstallerUrl` (the new release tag) and `InstallerSha256`. Get the hash with `winget hash .\Audriva.exe`, or copy it from the downloaded `Audriva.exe.sha256`.
- `Audriva.Audriva.locale.en-US.yaml`: `PackageVersion` and `ReleaseNotesUrl`.

Then validate the folder and commit:

```powershell
winget validate --manifest .\packaging\winget\manifests\a\Audriva\Audriva\X.Y.Z
```

To publish the package, open a pull request to `microsoft/winget-pkgs` with the folder copied to `manifests/a/Audriva/Audriva/X.Y.Z/`. `Audriva` is a working name, so the `Audriva.Audriva` identifier is not an official publisher prefix: winget moderation may ask you to rename the identifier or choose a publisher before the first submission. If that happens, update the manifests and the README winget command together.

## If the workflow fails

Nothing is published when a step fails before `Create GitHub Release and attach assets`. To retry:

```powershell
git push --delete origin vX.Y.Z   # remove the tag on GitHub
git tag -d vX.Y.Z                 # remove the local tag
# fix the problem on main, commit and push
git tag -a vX.Y.Z -m "Audriva X.Y.Z"
git push origin vX.Y.Z
```

If the release was created but the notes are wrong, edit the notes in place (see [Step 6](#step-6--check-the-release-notes)) and do not move the tag. If the assets or the binary are wrong, fix the problem on `main`, tell users in a new PATCH release, and do not move the old tag. A moved tag breaks the link between the tag and the binary that people already downloaded.

## Manual release (only if Actions is unavailable)

Run the same steps the workflow runs, from a clean checkout of the tagged commit:

```powershell
.\Test-Quality.ps1 -Build
gh release create vX.Y.Z `
  artifacts/win-x64/Audriva.exe `
  artifacts/win-x64/Audriva.exe.sha256 `
  Install-Audriva.ps1 `
  Uninstall-Audriva.ps1 `
  --title "Audriva X.Y.Z" `
  --notes-file notes.md `
  --verify-tag
```

## Optional repo settings after a release

- Keep the **social preview image** (`docs/images/social-preview.png`) current: Settings → Social preview → Edit → Upload an image.
- Confirm CodeQL and Dependabot have no open alerts: Security → **Code scanning** and **Dependabot**.

## Checklist

- [ ] Version updated in all files in the table
- [ ] `CHANGELOG.md` has the `X.Y.Z` section and a fresh `Unreleased` heading
- [ ] `dotnet build Audriva.sln -c Release` passes with 0 warnings
- [ ] `.\Test-Quality.ps1 -Build` passes (80 static checks plus the 4 IPC tests, reported as 81/81), `Audriva.exe` produced
- [ ] `python .\Test-StaticQuality.py` passes (82/82)
- [ ] Hardware checks done or the gap is stated in the commit message
- [ ] Commit `Release vX.Y.Z` pushed to `main`
- [ ] Annotated tag `vX.Y.Z` pushed
- [ ] `Release` workflow passed (tag matches the project and installer version)
- [ ] Release notes from the changelog section read correctly
- [ ] Assets present and SHA-256 matches the downloaded exe
- [ ] Installer tested on a clean Windows PC or VM
