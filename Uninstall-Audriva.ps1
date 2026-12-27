<#
.SYNOPSIS
    Cleanly uninstalls Audriva and removes all per-user Windows registrations.

.PARAMETER RemoveSettings
    Also remove the saved theme preference registry key (HKCU\Software\Audriva).
#>
[CmdletBinding()]
param(
    [switch]$RemoveSettings
)

$ErrorActionPreference = 'Stop'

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
$desktopLnk = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Audriva.lnk'
foreach ($lnk in @($startMenuLnk, $desktopLnk)) {
    if (Test-Path -LiteralPath $lnk) {
        Remove-Item -LiteralPath $lnk -Force
    }
}

# Remove Windows registry registrations.
foreach ($key in @(
    'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Audriva',
    'HKCU:\Software\Microsoft\Windows\CurrentVersion\App Paths\Audriva.exe',
    'HKCU:\Software\Classes\Applications\Audriva.exe',
    'HKCU:\Software\Classes\AppUserModelId\Audriva.Audriva'
)) {
    if (Test-Path -LiteralPath $key) {
        Remove-Item -LiteralPath $key -Recurse -Force
    }
}

$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
if (Get-ItemProperty -Path $runKey -Name $appName -ErrorAction SilentlyContinue) {
    Remove-ItemProperty -Path $runKey -Name $appName -Force
}

if ($RemoveSettings -and (Test-Path -LiteralPath 'HKCU:\Software\Audriva')) {
    Remove-Item -LiteralPath 'HKCU:\Software\Audriva' -Recurse -Force
}

# Remove notification icon cache & install folder (scheduled if script runs from inside $installDir).
$notifPng = Join-Path $env:LOCALAPPDATA 'Audriva\NotificationIcon.png'
if (Test-Path -LiteralPath $notifPng) {
    Remove-Item -LiteralPath $notifPng -Force -ErrorAction SilentlyContinue
}

if (Test-Path -LiteralPath $installDir) {
    $selfInInstall = $PSScriptRoot.TrimEnd('\') -ieq $installDir.TrimEnd('\')
    if ($selfInInstall) {
        Start-Process -FilePath 'cmd.exe' -WindowStyle Hidden -ArgumentList "/c ping 127.0.0.1 -n 2 > nul & rmdir /s /q `"$installDir`""
    }
    else {
        Remove-Item -LiteralPath $installDir -Recurse -Force
    }
}

Write-Host "Audriva has been uninstalled and unregistered from Windows." -ForegroundColor Green
if (-not $RemoveSettings) {
    Write-Host "Theme preference under HKCU:\Software\Audriva was preserved (pass -RemoveSettings to delete it)."
}
