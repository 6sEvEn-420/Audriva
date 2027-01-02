<#
.SYNOPSIS
    Cleanly uninstalls Audriva and removes all per-user Windows registrations.

.PARAMETER RemoveSettings
    Also remove the saved settings registry key (HKCU\Software\Audriva: DarkMode, LastDeviceId, AutoConnect, RememberInputGain and saved input gain levels).
#>
[CmdletBinding()]
param(
    [switch]$RemoveSettings
)

$ErrorActionPreference = 'Stop'

$regRoot = if ($env:AUDRIVA_TEST_REGISTRY_PREFIX) { $env:AUDRIVA_TEST_REGISTRY_PREFIX } else { 'HKCU:\Software' }
$appName = 'Audriva'
$installDir = Join-Path $env:LOCALAPPDATA 'Programs\Audriva'
$installedExe = Join-Path $installDir 'Audriva.exe'

$running = Get-Process -Name 'Audriva' -ErrorAction SilentlyContinue |
    Where-Object {
        try { $_.Path -and ([string]::Equals($_.Path, $installedExe, [StringComparison]::OrdinalIgnoreCase)) }
        catch { $false }
    }
if ($running) {
    throw "Audriva is currently running from $installedExe. Exit it from the tray menu and rerun Uninstall-Audriva.ps1."
}

# Remove shortcuts.
$startMenuLnk = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Audriva.lnk'
$desktopDir = if ($env:AUDRIVA_TEST_DESKTOP_DIR) { $env:AUDRIVA_TEST_DESKTOP_DIR } else { [Environment]::GetFolderPath('Desktop') }
$desktopLnk = Join-Path $desktopDir 'Audriva.lnk'
foreach ($lnk in @($startMenuLnk, $desktopLnk)) {
    if (Test-Path -LiteralPath $lnk) {
        Remove-Item -LiteralPath $lnk -Force
    }
}

# Remove Windows registry registrations.
foreach ($key in @(
    "$regRoot\Microsoft\Windows\CurrentVersion\Uninstall\Audriva",
    "$regRoot\Microsoft\Windows\CurrentVersion\App Paths\Audriva.exe",
    "$regRoot\Classes\Applications\Audriva.exe",
    "$regRoot\Classes\AppUserModelId\Audriva.Audriva"
)) {
    if (Test-Path -LiteralPath $key) {
        Remove-Item -LiteralPath $key -Recurse -Force
    }
}

$runKey = "$regRoot\Microsoft\Windows\CurrentVersion\Run"
if (Get-ItemProperty -Path $runKey -Name $appName -ErrorAction SilentlyContinue) {
    Remove-ItemProperty -Path $runKey -Name $appName -Force
}

$settingsKey = "$regRoot\Audriva"
if ($RemoveSettings -and (Test-Path -LiteralPath $settingsKey)) {
    Remove-Item -LiteralPath $settingsKey -Recurse -Force
}

# Remove the notification icon cache, then the cache folder if nothing else is in it.
$notifDir = Join-Path $env:LOCALAPPDATA 'Audriva'
$notifPng = Join-Path $notifDir 'NotificationIcon.png'
if (Test-Path -LiteralPath $notifPng) {
    Remove-Item -LiteralPath $notifPng -Force -ErrorAction SilentlyContinue
}
if ((Test-Path -LiteralPath $notifDir) -and -not (Get-ChildItem -LiteralPath $notifDir -Force -ErrorAction SilentlyContinue | Select-Object -First 1)) {
    Remove-Item -LiteralPath $notifDir -Force -ErrorAction SilentlyContinue
}

# Remove the install folder. When this script runs from inside that folder, a hidden PowerShell
# process waits for this one to exit and then removes the folder with Remove-Item -LiteralPath.
if (Test-Path -LiteralPath $installDir) {
    $selfInInstall = $PSScriptRoot.TrimEnd('\') -ieq $installDir.TrimEnd('\')
    if ($selfInInstall) {
        $env:AUDRIVA_UNINSTALL_DIR = $installDir
        $cleanup = 'Set-Location -LiteralPath $env:TEMP; Start-Sleep -Milliseconds 800; if (Test-Path -LiteralPath $env:AUDRIVA_UNINSTALL_DIR) { Remove-Item -LiteralPath $env:AUDRIVA_UNINSTALL_DIR -Recurse -Force -ErrorAction SilentlyContinue }'
        $powershellExe = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
        Start-Process -FilePath $powershellExe -WindowStyle Hidden -ArgumentList "-NoProfile -ExecutionPolicy Bypass -Command `"$cleanup`""
    }
    else {
        Remove-Item -LiteralPath $installDir -Recurse -Force
    }
}

Write-Host "Audriva has been uninstalled and unregistered from Windows." -ForegroundColor Green
if (-not $RemoveSettings) {
    Write-Host "Saved settings under HKCU:\Software\Audriva (DarkMode, LastDeviceId, AutoConnect, RememberInputGain and saved input gain levels) were preserved (pass -RemoveSettings to delete them)."
}
