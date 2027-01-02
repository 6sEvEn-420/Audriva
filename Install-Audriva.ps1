<#
.SYNOPSIS
    Installs and registers Audriva per-user on Windows 10/11 (no administrator privileges required).

.DESCRIPTION
    Copies Audriva to %LOCALAPPDATA%\Programs\Audriva, creates a Start Menu shortcut
    tagged with Audriva's AppUserModelID (Audriva.Audriva), registers the app in
    Windows "Installed apps" (Add/Remove Programs) and App Paths (Win+R "Audriva"),
    and optionally adds a Desktop shortcut or Windows Startup entry.

.PARAMETER DesktopShortcut
    Also create an Audriva shortcut on the user's Desktop.

.PARAMETER StartWithWindows
    Register Audriva to launch automatically when you sign in to Windows. It starts hidden in the tray.

.PARAMETER SourceExe
    Optional explicit path to Audriva.exe. Defaults to artifacts\win-x64\Audriva.exe, then Audriva.exe next to this script.
#>
[CmdletBinding()]
param(
    [switch]$DesktopShortcut,
    [switch]$StartWithWindows,
    [string]$SourceExe
)

$ErrorActionPreference = 'Stop'

$appName = 'Audriva'
$appVersion = '0.7.0'
$publisher = 'Audriva Project'
$appUserModelId = 'Audriva.Audriva'
$installDir = Join-Path $env:LOCALAPPDATA 'Programs\Audriva'
$regRoot = if ($env:AUDRIVA_TEST_REGISTRY_PREFIX) { $env:AUDRIVA_TEST_REGISTRY_PREFIX } else { 'HKCU:\Software' }
$uninstallRegPath = "$regRoot\Microsoft\Windows\CurrentVersion\Uninstall\Audriva"
$appPathsRegPath = "$regRoot\Microsoft\Windows\CurrentVersion\App Paths\Audriva.exe"
$applicationsRegPath = "$regRoot\Classes\Applications\Audriva.exe"
$runRegPath = "$regRoot\Microsoft\Windows\CurrentVersion\Run"
$aumidRegPath = "$regRoot\Classes\AppUserModelId\$appUserModelId"

$root = $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($SourceExe)) {
    $candidates = @(
        (Join-Path $root 'artifacts\win-x64\Audriva.exe'),
        (Join-Path $root 'Audriva.exe')
    )
    $found = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if ($found) {
        $SourceExe = $found
    }
    else {
        throw "Could not find Audriva.exe. Put Audriva.exe in the same folder as Install-Audriva.ps1, or pass -SourceExe <path>. When building from source, run .\Build-Release.ps1 first."
    }
}

$installedExe = Join-Path $installDir 'Audriva.exe'
$runningInstalled = Get-Process -Name 'Audriva' -ErrorAction SilentlyContinue |
    Where-Object {
        try { $_.Path -and ([string]::Equals($_.Path, $installedExe, [StringComparison]::OrdinalIgnoreCase)) }
        catch { $false }
    }
if ($runningInstalled) {
    throw "The installed copy of Audriva is currently running ($installedExe). Exit it from the tray menu and rerun Install-Audriva.ps1."
}

$uninstallSrc = Join-Path $root 'Uninstall-Audriva.ps1'
if (-not (Test-Path -LiteralPath $uninstallSrc)) {
    throw "Uninstall-Audriva.ps1 was not found next to Install-Audriva.ps1. Extract the whole release zip, or keep both scripts in the same folder, then rerun."
}

New-Item -ItemType Directory -Force -Path $installDir | Out-Null

# Copy executable and official metadata files.
Copy-Item -LiteralPath $SourceExe -Destination $installedExe -Force
foreach ($meta in @('LICENSE.txt', 'README.md', 'CHANGELOG.md')) {
    $src = Join-Path $root $meta
    if (Test-Path -LiteralPath $src) {
        Copy-Item -LiteralPath $src -Destination (Join-Path $installDir $meta) -Force
    }
}

# Always install the uninstaller, so Settings -> Installed apps -> Uninstall works.
$uninstallTarget = Join-Path $installDir 'Uninstall-Audriva.ps1'
Copy-Item -LiteralPath $uninstallSrc -Destination $uninstallTarget -Force

$iconSrc = Join-Path $root 'src\Audriva\Audriva.ico'
$installedIcon = Join-Path $installDir 'Audriva.ico'
if (Test-Path -LiteralPath $iconSrc) {
    Copy-Item -LiteralPath $iconSrc -Destination $installedIcon -Force
}

$iconRef = if (Test-Path -LiteralPath $installedIcon) { $installedIcon } else { "$installedExe,0" }

# Create Start Menu shortcut with explicit AppUserModelID for unified Windows 11 notifications & taskbar pinning.
$startMenuDir = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs'
$startMenuLnk = Join-Path $startMenuDir 'Audriva.lnk'

$shell = New-Object -ComObject WScript.Shell
$lnk = $shell.CreateShortcut($startMenuLnk)
$lnk.TargetPath = $installedExe
$lnk.WorkingDirectory = $installDir
$lnk.IconLocation = $iconRef
$lnk.Description = 'Bluetooth audio relay for Windows.'
$lnk.Save()

# Tag Start Menu .lnk with System.AppUserModel.ID via Win32 IPropertyStore.
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

public static class ShortcutAppId
{
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct PROPERTYKEY
    {
        public Guid fmtid;
        public uint pid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROPVARIANT
    {
        public ushort vt;
        public ushort r1, r2, r3;
        public IntPtr ptr;
        public int pad;
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        int GetCount(out uint cProps);
        int GetAt(uint iProp, out PROPERTYKEY pkey);
        int GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);
        int SetValue(ref PROPERTYKEY key, ref PROPVARIANT pv);
        int Commit();
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink { }

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PROPVARIANT pvar);

    public static void SetAppUserModelId(string linkPath, string appId)
    {
        var link = (IPersistFile)new ShellLink();
        link.Load(linkPath, 2 /* STGM_READWRITE */);
        var store = (IPropertyStore)link;
        var key = new PROPERTYKEY
        {
            fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),
            pid = 5
        };
        var pv = new PROPVARIANT
        {
            vt = 31, // VT_LPWSTR
            ptr = Marshal.StringToCoTaskMemUni(appId)
        };
        try
        {
            int hr = store.SetValue(ref key, ref pv);
            if (hr < 0) Marshal.ThrowExceptionForHR(hr);
            hr = store.Commit();
            if (hr < 0) Marshal.ThrowExceptionForHR(hr);
            link.Save(linkPath, true);
        }
        finally
        {
            PropVariantClear(ref pv);
        }
    }
}
"@
try {
    [ShortcutAppId]::SetAppUserModelId($startMenuLnk, $appUserModelId)
}
catch {
    Write-Warning "Start Menu shortcut created, but AppUserModelID tagging failed: $_"
}

if ($DesktopShortcut) {
    $desktopDir = if ($env:AUDRIVA_TEST_DESKTOP_DIR) { $env:AUDRIVA_TEST_DESKTOP_DIR } else { [Environment]::GetFolderPath('Desktop') }
    $desktopLnk = Join-Path $desktopDir 'Audriva.lnk'
    $dLnk = $shell.CreateShortcut($desktopLnk)
    $dLnk.TargetPath = $installedExe
    $dLnk.WorkingDirectory = $installDir
    $dLnk.IconLocation = $iconRef
    $dLnk.Description = 'Bluetooth audio relay for Windows.'
    $dLnk.Save()
    try { [ShortcutAppId]::SetAppUserModelId($desktopLnk, $appUserModelId) } catch { }
}

# Register in HKCU Apps & Features / Installed apps.
$installedSizeBytes = (Get-ChildItem -LiteralPath $installDir -File | Measure-Object -Property Length -Sum).Sum
$estimatedSizeKb = [int][Math]::Ceiling($installedSizeBytes / 1KB)
$uninstallScript = Join-Path $installDir 'Uninstall-Audriva.ps1'
$powershellExe = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
$uninstallCmd = "`"$powershellExe`" -NoProfile -ExecutionPolicy Bypass -File `"$uninstallScript`""

New-Item -Path $uninstallRegPath -Force | Out-Null
Set-ItemProperty -Path $uninstallRegPath -Name 'DisplayName' -Value $appName
Set-ItemProperty -Path $uninstallRegPath -Name 'DisplayVersion' -Value $appVersion
Set-ItemProperty -Path $uninstallRegPath -Name 'Publisher' -Value $publisher
Set-ItemProperty -Path $uninstallRegPath -Name 'DisplayIcon' -Value $iconRef
Set-ItemProperty -Path $uninstallRegPath -Name 'InstallLocation' -Value $installDir
Set-ItemProperty -Path $uninstallRegPath -Name 'InstallDate' -Value (Get-Date -Format 'yyyyMMdd')
Set-ItemProperty -Path $uninstallRegPath -Name 'UninstallString' -Value $uninstallCmd
Set-ItemProperty -Path $uninstallRegPath -Name 'QuietUninstallString' -Value $uninstallCmd
Set-ItemProperty -Path $uninstallRegPath -Name 'EstimatedSize' -Value $estimatedSizeKb -Type DWord
Set-ItemProperty -Path $uninstallRegPath -Name 'NoModify' -Value 1 -Type DWord
Set-ItemProperty -Path $uninstallRegPath -Name 'NoRepair' -Value 1 -Type DWord
Set-ItemProperty -Path $uninstallRegPath -Name 'Comments' -Value 'Bluetooth audio relay for Windows.'

# Register App Paths so Win+R -> "Audriva" launches it instantly.
New-Item -Path $appPathsRegPath -Force | Out-Null
Set-ItemProperty -Path $appPathsRegPath -Name '(Default)' -Value $installedExe
Set-ItemProperty -Path $appPathsRegPath -Name 'Path' -Value $installDir

# Register FriendlyAppName for Windows shell recognition.
New-Item -Path $applicationsRegPath -Force | Out-Null
Set-ItemProperty -Path $applicationsRegPath -Name 'FriendlyAppName' -Value $appName
Set-ItemProperty -Path $applicationsRegPath -Name 'ApplicationCompany' -Value $publisher
New-Item -Path (Join-Path $applicationsRegPath 'DefaultIcon') -Force | Out-Null
Set-ItemProperty -Path (Join-Path $applicationsRegPath 'DefaultIcon') -Name '(Default)' -Value $iconRef
New-Item -Path (Join-Path $applicationsRegPath 'shell\open\command') -Force | Out-Null
Set-ItemProperty -Path (Join-Path $applicationsRegPath 'shell\open\command') -Name '(Default)' -Value "`"$installedExe`" `"%1`""

# Ensure Notification Identity key exists without wiping IconUri written by the app.
if (-not (Test-Path -LiteralPath $aumidRegPath)) {
    New-Item -Path $aumidRegPath -Force | Out-Null
}
Set-ItemProperty -Path $aumidRegPath -Name 'DisplayName' -Value $appName
$notifPng = Join-Path $env:LOCALAPPDATA 'Audriva\NotificationIcon.png'
if (Test-Path -LiteralPath $notifPng) {
    Set-ItemProperty -Path $aumidRegPath -Name 'IconUri' -Value $notifPng -Type ExpandString
}

# Optional Launch at Windows startup.
if ($StartWithWindows) {
    Set-ItemProperty -Path $runRegPath -Name $appName -Value "`"$installedExe`" --tray"
}

Write-Host ''
Write-Host "Audriva $appVersion installed & registered with Windows (per-user, no admin)." -ForegroundColor Green
Write-Host "  Install location : $installDir"
Write-Host "  Start Menu       : $startMenuLnk"
Write-Host "  Run command      : Win+R -> Audriva"
Write-Host "  Installed apps   : Settings -> Apps -> Installed apps -> Audriva"
if ($DesktopShortcut) { Write-Host "  Desktop shortcut : Created" }
if ($StartWithWindows) { Write-Host "  Windows startup  : Enabled" }
Write-Host ''
