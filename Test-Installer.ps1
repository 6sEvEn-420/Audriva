<#
.SYNOPSIS
    Runs automated install, upgrade, safety and uninstall integration tests for
    Install-Audriva.ps1 and Uninstall-Audriva.ps1 in an isolated sandbox.

.DESCRIPTION
    Executes the real installer and uninstaller scripts in child Windows PowerShell
    processes with redirected LOCALAPPDATA / APPDATA, AUDRIVA_TEST_DESKTOP_DIR and
    AUDRIVA_TEST_REGISTRY_PREFIX so a developer's real Audriva installation, Desktop
    and HKCU settings are never touched. Uses a tiny compiled dummy Audriva.exe and
    plain PowerShell assertions (no Pester or NuGet dependency).
#>
[CmdletBinding()]
param(
    [switch]$KeepTemp
)

$ErrorActionPreference = 'Stop'
$repoRoot = $PSScriptRoot
$installerSrc = Join-Path $repoRoot 'Install-Audriva.ps1'
$uninstallerSrc = Join-Path $repoRoot 'Uninstall-Audriva.ps1'
$csprojPath = Join-Path $repoRoot 'src\Audriva\Audriva.csproj'
$powershellExe = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'

$projectXml = [xml](Get-Content -LiteralPath $csprojPath -Raw)
$expectedVersion = $projectXml.SelectSingleNode('//PropertyGroup/Version').InnerText

$checks = [System.Collections.Generic.List[object]]::new()
function Add-Check {
    param(
        [string]$Name,
        [bool]$Passed,
        [string]$Details = ''
    )
    $script:checks.Add([pscustomobject]@{ Name = $Name; Passed = $Passed; Details = $Details })
}

# Helper to read System.AppUserModel.ID from a .lnk file using Win32 IPropertyStore.
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

public static class ShortcutAppIdReader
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

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetLongPathName(string shortPath, System.Text.StringBuilder longPath, int longPathLength);

    public static string ToLongPath(string path)
    {
        var sb = new System.Text.StringBuilder(1024);
        int len = GetLongPathName(path, sb, sb.Capacity);
        if (len > sb.Capacity)
        {
            sb = new System.Text.StringBuilder(len + 1);
            len = GetLongPathName(path, sb, sb.Capacity);
        }
        return len > 0 ? sb.ToString() : path;
    }

    public static string GetAppUserModelId(string linkPath)
    {
        var link = (IPersistFile)new ShellLink();
        link.Load(linkPath, 0 /* STGM_READ */);
        var store = (IPropertyStore)link;
        var key = new PROPERTYKEY
        {
            fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),
            pid = 5
        };
        PROPVARIANT pv;
        int hr = store.GetValue(ref key, out pv);
        if (hr < 0) Marshal.ThrowExceptionForHR(hr);
        try
        {
            if (pv.vt == 31 && pv.ptr != IntPtr.Zero) // VT_LPWSTR
            {
                return Marshal.PtrToStringUni(pv.ptr);
            }
            return null;
        }
        finally
        {
            PropVariantClear(ref pv);
        }
    }
}
"@

function Invoke-IsolatedScript {
    param(
        [string]$ScriptPath,
        [string[]]$ScriptArgs = @(),
        [hashtable]$EnvOverrides = @{}
    )

    $psi = [System.Diagnostics.ProcessStartInfo]::new()
    $psi.FileName = $powershellExe
    $psi.UseShellExecute = $false
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.CreateNoWindow = $true

    $quotedArgs = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$ScriptPath`"")
    foreach ($a in $ScriptArgs) {
        if ($a -match '\s') { $quotedArgs += "`"$a`"" } else { $quotedArgs += $a }
    }
    $psi.Arguments = $quotedArgs -join ' '

    foreach ($k in $EnvOverrides.Keys) {
        $psi.EnvironmentVariables[$k] = $EnvOverrides[$k]
    }

    $proc = [System.Diagnostics.Process]::Start($psi)
    # Drain stderr while reading stdout so a large error output cannot fill the pipe and deadlock.
    $stderrTask = $proc.StandardError.ReadToEndAsync()
    $stdout = $proc.StandardOutput.ReadToEnd()
    $proc.WaitForExit()
    $stderr = $stderrTask.GetAwaiter().GetResult()

    return [pscustomobject]@{
        ExitCode = $proc.ExitCode
        Stdout   = $stdout
        Stderr   = $stderr
        Output   = "$stdout`n$stderr"
    }
}

function New-StagingBundle {
    param(
        [string]$Dir,
        [string]$ExeSource,
        [switch]$OmitUninstaller
    )
    New-Item -ItemType Directory -Force -Path $Dir | Out-Null
    Copy-Item -LiteralPath $installerSrc -Destination (Join-Path $Dir 'Install-Audriva.ps1') -Force
    if (-not $OmitUninstaller) {
        Copy-Item -LiteralPath $uninstallerSrc -Destination (Join-Path $Dir 'Uninstall-Audriva.ps1') -Force
    }
    Copy-Item -LiteralPath $ExeSource -Destination (Join-Path $Dir 'Audriva.exe') -Force
    foreach ($meta in @('LICENSE.txt', 'README.md', 'CHANGELOG.md')) {
        $src = Join-Path $repoRoot $meta
        if (Test-Path -LiteralPath $src) {
            Copy-Item -LiteralPath $src -Destination (Join-Path $Dir $meta) -Force
        }
    }
    $iconSrc = Join-Path $repoRoot 'src\Audriva\Audriva.ico'
    if (Test-Path -LiteralPath $iconSrc) {
        $iconDestDir = Join-Path $Dir 'src\Audriva'
        New-Item -ItemType Directory -Force -Path $iconDestDir | Out-Null
        Copy-Item -LiteralPath $iconSrc -Destination (Join-Path $iconDestDir 'Audriva.ico') -Force
    }
}

function New-SandboxEnv {
    param(
        [string]$Root,
        [string]$RegRoot
    )
    $localAppData = Join-Path $Root 'LocalAppData'
    $appData = Join-Path $Root 'AppData'
    $desktop = Join-Path $Root 'Desktop'
    $startMenuDir = Join-Path $appData 'Microsoft\Windows\Start Menu\Programs'
    New-Item -ItemType Directory -Force -Path $localAppData, $startMenuDir, $desktop | Out-Null
    # Pre-create the Run key to mirror a standard Windows user profile.
    New-Item -Path "$RegRoot\Microsoft\Windows\CurrentVersion\Run" -Force | Out-Null
    return [pscustomobject]@{
        Root         = $Root
        LocalAppData = $localAppData
        AppData      = $appData
        Desktop      = $desktop
        StartMenuDir = $startMenuDir
        InstallDir   = Join-Path $localAppData 'Programs\Audriva'
        InstalledExe = Join-Path $localAppData 'Programs\Audriva\Audriva.exe'
        StartMenuLnk = Join-Path $startMenuDir 'Audriva.lnk'
        DesktopLnk   = Join-Path $desktop 'Audriva.lnk'
        NotifDir     = Join-Path $localAppData 'Audriva'
        NotifPng     = Join-Path $localAppData 'Audriva\NotificationIcon.png'
        RegRoot      = $RegRoot
        Env          = @{
            LOCALAPPDATA                 = $localAppData
            APPDATA                      = $appData
            AUDRIVA_TEST_DESKTOP_DIR     = $desktop
            AUDRIVA_TEST_REGISTRY_PREFIX = $RegRoot
        }
    }
}

$runId = [Guid]::NewGuid().ToString('N').Substring(0, 12)
# Expand 8.3 short paths (e.g. C:\Users\RUNNER~1\... on GitHub Actions) so comparisons match
# the long paths WScript.Shell persists in .lnk TargetPath.
$longTempBase = [ShortcutAppIdReader]::ToLongPath($env:TEMP)
$tempRoot = Join-Path $longTempBase "AudrivaInstallerTest_$runId"
$testRegBase = "HKCU:\Software\AudrivaInstallerTest_$runId"
$shell = New-Object -ComObject WScript.Shell
$startedProcs = [System.Collections.Generic.List[System.Diagnostics.Process]]::new()

try {
    New-Item -ItemType Directory -Force -Path $tempRoot | Out-Null

    # Use two distinct signed Windows system executables as tiny dummy Audriva.exe fixtures
    # (avoids compiling unsigned temp binaries that antivirus heuristics may quarantine).
    $dummyDir = Join-Path $tempRoot 'dummy'
    New-Item -ItemType Directory -Force -Path $dummyDir | Out-Null
    $dummyV1 = Join-Path $dummyDir 'Audriva_v1.exe'
    $dummyV2 = Join-Path $dummyDir 'Audriva_v2.exe'
    Copy-Item -LiteralPath (Join-Path $env:SystemRoot 'System32\whoami.exe') -Destination $dummyV1 -Force
    Copy-Item -LiteralPath (Join-Path $env:SystemRoot 'System32\cmd.exe') -Destination $dummyV2 -Force

    $v1Hash = (Get-FileHash -LiteralPath $dummyV1 -Algorithm SHA256).Hash
    $v2Hash = (Get-FileHash -LiteralPath $dummyV2 -Algorithm SHA256).Hash

    # -------------------------------------------------------------------------
    # Scenario 1: Fresh install (default switches)
    # -------------------------------------------------------------------------
    $s1Reg = "$testRegBase\Fresh\Software"
    $s1 = New-SandboxEnv -Root (Join-Path $tempRoot 's1_fresh') -RegRoot $s1Reg
    $s1Stage = Join-Path $tempRoot 's1_stage'
    New-StagingBundle -Dir $s1Stage -ExeSource $dummyV1

    $r1 = Invoke-IsolatedScript -ScriptPath (Join-Path $s1Stage 'Install-Audriva.ps1') -EnvOverrides $s1.Env
    Add-Check 'Fresh install exits with code 0' ($r1.ExitCode -eq 0) $r1.Output

    $expectedFiles = @('Audriva.exe', 'Uninstall-Audriva.ps1', 'LICENSE.txt', 'README.md', 'CHANGELOG.md', 'Audriva.ico')
    $missingFiles = @($expectedFiles | Where-Object { -not (Test-Path -LiteralPath (Join-Path $s1.InstallDir $_)) })
    Add-Check 'Fresh install copies executable, uninstaller, icon and docs' ($missingFiles.Count -eq 0) ($missingFiles -join ', ')

    $installedHash1 = if (Test-Path -LiteralPath $s1.InstalledExe) { (Get-FileHash -LiteralPath $s1.InstalledExe -Algorithm SHA256).Hash } else { '' }
    Add-Check 'Fresh install copies exact Audriva.exe bytes' ($installedHash1 -eq $v1Hash)

    $s1LnkExists = Test-Path -LiteralPath $s1.StartMenuLnk
    Add-Check 'Fresh install creates Start Menu shortcut' $s1LnkExists
    if ($s1LnkExists) {
        $lnkObj = $shell.CreateShortcut($s1.StartMenuLnk)
        Add-Check 'Start Menu shortcut targets installed Audriva.exe' ($lnkObj.TargetPath -ieq $s1.InstalledExe) $lnkObj.TargetPath
        Add-Check 'Start Menu shortcut sets working directory to install folder' ($lnkObj.WorkingDirectory -ieq $s1.InstallDir) $lnkObj.WorkingDirectory
        $aumid = [ShortcutAppIdReader]::GetAppUserModelId($s1.StartMenuLnk)
        Add-Check 'Start Menu shortcut sets AppUserModelID to Audriva.Audriva' ($aumid -eq 'Audriva.Audriva') "Actual: $aumid"
    }

    $uninstKey = "$s1Reg\Microsoft\Windows\CurrentVersion\Uninstall\Audriva"
    $uninstProps = Get-ItemProperty -LiteralPath $uninstKey -ErrorAction SilentlyContinue
    Add-Check 'Fresh install writes Installed apps registry metadata' (
        $null -ne $uninstProps -and
        $uninstProps.DisplayName -eq 'Audriva' -and
        $uninstProps.DisplayVersion -eq $expectedVersion -and
        $uninstProps.Publisher -eq 'Audriva Project' -and
        $uninstProps.InstallLocation -ieq $s1.InstallDir -and
        $uninstProps.UninstallString -like "*Uninstall-Audriva.ps1*" -and
        $uninstProps.NoModify -eq 1 -and
        $uninstProps.NoRepair -eq 1 -and
        $uninstProps.EstimatedSize -gt 0
    )

    $appPathsKey = "$s1Reg\Microsoft\Windows\CurrentVersion\App Paths\Audriva.exe"
    $appPathsProps = Get-ItemProperty -LiteralPath $appPathsKey -ErrorAction SilentlyContinue
    Add-Check 'Fresh install writes App Paths registry values' (
        $null -ne $appPathsProps -and
        $appPathsProps.'(default)' -ieq $s1.InstalledExe -and
        $appPathsProps.Path -ieq $s1.InstallDir
    )

    $appsKey = "$s1Reg\Classes\Applications\Audriva.exe"
    $appsProps = Get-ItemProperty -LiteralPath $appsKey -ErrorAction SilentlyContinue
    $appsCmd = Get-ItemProperty -LiteralPath "$appsKey\shell\open\command" -ErrorAction SilentlyContinue
    $appsIcon = Get-ItemProperty -LiteralPath "$appsKey\DefaultIcon" -ErrorAction SilentlyContinue
    Add-Check 'Fresh install writes Applications registry values' (
        $null -ne $appsProps -and
        $appsProps.FriendlyAppName -eq 'Audriva' -and
        $appsProps.ApplicationCompany -eq 'Audriva Project' -and
        $appsCmd.'(default)' -eq "`"$($s1.InstalledExe)`" `"%1`"" -and
        $appsIcon.'(default)' -ieq (Join-Path $s1.InstallDir 'Audriva.ico')
    )

    $aumidKey = "$s1Reg\Classes\AppUserModelId\Audriva.Audriva"
    $aumidProps = Get-ItemProperty -LiteralPath $aumidKey -ErrorAction SilentlyContinue
    Add-Check 'Fresh install writes AppUserModelId DisplayName' ($null -ne $aumidProps -and $aumidProps.DisplayName -eq 'Audriva')

    $runKey = "$s1Reg\Microsoft\Windows\CurrentVersion\Run"
    $runProp = if (Test-Path -LiteralPath $runKey) { Get-ItemProperty -LiteralPath $runKey -Name 'Audriva' -ErrorAction SilentlyContinue } else { $null }
    Add-Check 'Default install does not create Desktop shortcut or Run entry' (
        (-not (Test-Path -LiteralPath $s1.DesktopLnk)) -and ($null -eq $runProp)
    )

    # -------------------------------------------------------------------------
    # Scenario 2: Fresh install with -DesktopShortcut and -StartWithWindows
    # -------------------------------------------------------------------------
    $s2Reg = "$testRegBase\Switches\Software"
    $s2 = New-SandboxEnv -Root (Join-Path $tempRoot 's2_switches') -RegRoot $s2Reg
    $r2 = Invoke-IsolatedScript -ScriptPath (Join-Path $s1Stage 'Install-Audriva.ps1') -ScriptArgs @('-DesktopShortcut', '-StartWithWindows') -EnvOverrides $s2.Env
    Add-Check 'Install with -DesktopShortcut and -StartWithWindows exits 0' ($r2.ExitCode -eq 0) $r2.Output

    $s2DeskExists = Test-Path -LiteralPath $s2.DesktopLnk
    Add-Check '-DesktopShortcut creates Desktop shortcut with target and AUMID' (
        $s2DeskExists -and
        ($shell.CreateShortcut($s2.DesktopLnk).TargetPath -ieq $s2.InstalledExe) -and
        ([ShortcutAppIdReader]::GetAppUserModelId($s2.DesktopLnk) -eq 'Audriva.Audriva')
    )

    $s2RunKey = "$s2Reg\Microsoft\Windows\CurrentVersion\Run"
    $s2RunVal = (Get-ItemProperty -LiteralPath $s2RunKey -Name 'Audriva' -ErrorAction SilentlyContinue).Audriva
    Add-Check '-StartWithWindows writes Run startup value with --tray' ($s2RunVal -eq "`"$($s2.InstalledExe)`" --tray") "Actual: $s2RunVal"

    # -------------------------------------------------------------------------
    # Scenario 3: Upgrade preserves HKCU\Software\Audriva preferences
    # -------------------------------------------------------------------------
    $settingsKey = "$s1Reg\Audriva"
    $gainLevelsKey = "$settingsKey\InputGainLevels"
    New-Item -Path $gainLevelsKey -Force | Out-Null
    Set-ItemProperty -Path $settingsKey -Name 'DarkMode' -Value 1 -Type DWord
    Set-ItemProperty -Path $settingsKey -Name 'LastDeviceId' -Value 'bt-phone-fixture-01'
    Set-ItemProperty -Path $settingsKey -Name 'RememberInputGain' -Value 1 -Type DWord
    Set-ItemProperty -Path $gainLevelsKey -Name 'test-device-hash' -Value 42 -Type DWord
    Set-ItemProperty -Path $uninstKey -Name 'DisplayVersion' -Value '0.6.0'
    New-Item -ItemType Directory -Force -Path $s1.NotifDir | Out-Null
    Set-Content -LiteralPath $s1.NotifPng -Value 'png-placeholder' -Encoding Ascii

    $s1StageV2 = Join-Path $tempRoot 's1_stage_v2'
    New-StagingBundle -Dir $s1StageV2 -ExeSource $dummyV2

    $r3 = Invoke-IsolatedScript -ScriptPath (Join-Path $s1StageV2 'Install-Audriva.ps1') -ScriptArgs @('-DesktopShortcut', '-StartWithWindows') -EnvOverrides $s1.Env
    Add-Check 'Upgrade install exits with code 0' ($r3.ExitCode -eq 0) $r3.Output

    $installedHash2 = (Get-FileHash -LiteralPath $s1.InstalledExe -Algorithm SHA256).Hash
    Add-Check 'Upgrade replaces Audriva.exe with the new version' ($installedHash2 -eq $v2Hash)

    $upgradedVer = (Get-ItemProperty -LiteralPath $uninstKey).DisplayVersion
    Add-Check 'Upgrade updates DisplayVersion registration' ($upgradedVer -eq $expectedVersion) "Actual: $upgradedVer"

    $aumidAfter = Get-ItemProperty -LiteralPath $aumidKey
    Add-Check 'Upgrade sets NotificationIcon.png IconUri when cache exists' ($aumidAfter.IconUri -ieq $s1.NotifPng) "Actual: $($aumidAfter.IconUri)"

    $settingsAfter = Get-ItemProperty -LiteralPath $settingsKey -ErrorAction SilentlyContinue
    $gainAfter = Get-ItemProperty -LiteralPath $gainLevelsKey -ErrorAction SilentlyContinue
    Add-Check 'Upgrade preserves theme, LastDeviceId and saved input gain levels' (
        $null -ne $settingsAfter -and
        $settingsAfter.DarkMode -eq 1 -and
        $settingsAfter.LastDeviceId -eq 'bt-phone-fixture-01' -and
        $settingsAfter.RememberInputGain -eq 1 -and
        $null -ne $gainAfter -and
        $gainAfter.'test-device-hash' -eq 42
    )

    # -------------------------------------------------------------------------
    # Scenario 4: Safety check - missing Uninstall-Audriva.ps1 aborts cleanly
    # -------------------------------------------------------------------------
    $s4Reg = "$testRegBase\MissingUninst\Software"
    $s4 = New-SandboxEnv -Root (Join-Path $tempRoot 's4_missing_uninst') -RegRoot $s4Reg
    $s4Stage = Join-Path $tempRoot 's4_stage'
    New-StagingBundle -Dir $s4Stage -ExeSource $dummyV1 -OmitUninstaller

    $r4 = Invoke-IsolatedScript -ScriptPath (Join-Path $s4Stage 'Install-Audriva.ps1') -EnvOverrides $s4.Env
    Add-Check 'Missing Uninstall-Audriva.ps1 aborts with non-zero exit and message' (
        $r4.ExitCode -ne 0 -and
        $r4.Output -like '*Uninstall-Audriva.ps1 was not found next to Install-Audriva.ps1*'
    ) $r4.Output
    Add-Check 'Missing Uninstall-Audriva.ps1 makes no filesystem or registry changes' (
        (-not (Test-Path -LiteralPath $s4.InstallDir)) -and
        (-not (Test-Path -LiteralPath $s4.StartMenuLnk)) -and
        (-not (Test-Path -LiteralPath "$s4Reg\Microsoft\Windows\CurrentVersion\Uninstall\Audriva"))
    )

    # -------------------------------------------------------------------------
    # Scenario 5: Safety check - running installed copy blocks install & uninstall
    # -------------------------------------------------------------------------
    $heldProc = Start-Process -FilePath $s1.InstalledExe -ArgumentList '/c', 'ping -n 30 127.0.0.1 >nul' -WindowStyle Hidden -PassThru
    $startedProcs.Add($heldProc)
    Start-Sleep -Milliseconds 300
    try {
        $r5Install = Invoke-IsolatedScript -ScriptPath (Join-Path $s1StageV2 'Install-Audriva.ps1') -EnvOverrides $s1.Env
        Add-Check 'Running installed copy blocks Install-Audriva.ps1' (
            $r5Install.ExitCode -ne 0 -and
            $r5Install.Output -like '*installed copy of Audriva is currently running*'
        ) $r5Install.Output

        $r5Uninstall = Invoke-IsolatedScript -ScriptPath (Join-Path $s1StageV2 'Uninstall-Audriva.ps1') -EnvOverrides $s1.Env
        Add-Check 'Running installed copy blocks Uninstall-Audriva.ps1' (
            $r5Uninstall.ExitCode -ne 0 -and
            $r5Uninstall.Output -like '*Audriva is currently running from*'
        ) $r5Uninstall.Output
    }
    finally {
        if ($heldProc -and -not $heldProc.HasExited) {
            Stop-Process -Id $heldProc.Id -Force -ErrorAction SilentlyContinue
            $heldProc.WaitForExit(3000) | Out-Null
        }
    }

    # -------------------------------------------------------------------------
    # Scenario 6: Uninstall without -RemoveSettings keeps settings
    # -------------------------------------------------------------------------
    $r6 = Invoke-IsolatedScript -ScriptPath (Join-Path $s1StageV2 'Uninstall-Audriva.ps1') -EnvOverrides $s1.Env
    Add-Check 'Plain uninstall exits with code 0' ($r6.ExitCode -eq 0) $r6.Output

    $s1RunAfter = if (Test-Path -LiteralPath $runKey) { Get-ItemProperty -LiteralPath $runKey -Name 'Audriva' -ErrorAction SilentlyContinue } else { $null }
    Add-Check 'Plain uninstall removes files, shortcuts and notification icon cache' (
        (-not (Test-Path -LiteralPath $s1.InstallDir)) -and
        (-not (Test-Path -LiteralPath $s1.StartMenuLnk)) -and
        (-not (Test-Path -LiteralPath $s1.DesktopLnk)) -and
        (-not (Test-Path -LiteralPath $s1.NotifPng)) -and
        (-not (Test-Path -LiteralPath $s1.NotifDir))
    )
    Add-Check 'Plain uninstall removes all installer registry keys and Run value' (
        (-not (Test-Path -LiteralPath $uninstKey)) -and
        (-not (Test-Path -LiteralPath $appPathsKey)) -and
        (-not (Test-Path -LiteralPath $appsKey)) -and
        (-not (Test-Path -LiteralPath $aumidKey)) -and
        ($null -eq $s1RunAfter)
    )
    $settingsKept = Get-ItemProperty -LiteralPath $settingsKey -ErrorAction SilentlyContinue
    Add-Check 'Plain uninstall preserves Software\Audriva settings' (
        $null -ne $settingsKept -and
        $settingsKept.DarkMode -eq 1 -and
        $settingsKept.LastDeviceId -eq 'bt-phone-fixture-01'
    )

    # -------------------------------------------------------------------------
    # Scenario 7: Uninstall with -RemoveSettings deletes Software\Audriva
    # -------------------------------------------------------------------------
    $r7Install = Invoke-IsolatedScript -ScriptPath (Join-Path $s1StageV2 'Install-Audriva.ps1') -ScriptArgs @('-DesktopShortcut', '-StartWithWindows') -EnvOverrides $s1.Env
    $r7Uninstall = Invoke-IsolatedScript -ScriptPath (Join-Path $s1StageV2 'Uninstall-Audriva.ps1') -ScriptArgs @('-RemoveSettings') -EnvOverrides $s1.Env
    Add-Check 'Uninstall -RemoveSettings exits with code 0' ($r7Install.ExitCode -eq 0 -and $r7Uninstall.ExitCode -eq 0) $r7Uninstall.Output
    Add-Check 'Uninstall -RemoveSettings deletes Software\Audriva and all registrations' (
        (-not (Test-Path -LiteralPath $settingsKey)) -and
        (-not (Test-Path -LiteralPath $s1.InstallDir)) -and
        (-not (Test-Path -LiteralPath $s1.StartMenuLnk)) -and
        (-not (Test-Path -LiteralPath $s1.DesktopLnk)) -and
        (-not (Test-Path -LiteralPath $uninstKey)) -and
        (-not (Test-Path -LiteralPath $appPathsKey)) -and
        (-not (Test-Path -LiteralPath $appsKey)) -and
        (-not (Test-Path -LiteralPath $aumidKey))
    )

    # -------------------------------------------------------------------------
    # Scenario 8: Paths containing spaces (staging, install, shortcuts, uninstall)
    # -------------------------------------------------------------------------
    $s8Reg = "$testRegBase\Spaces\Software"
    $s8 = New-SandboxEnv -Root (Join-Path $tempRoot 'path with spaces') -RegRoot $s8Reg
    $s8Stage = Join-Path $tempRoot 'stage with spaces'
    New-StagingBundle -Dir $s8Stage -ExeSource $dummyV2

    $r8Install = Invoke-IsolatedScript -ScriptPath (Join-Path $s8Stage 'Install-Audriva.ps1') -ScriptArgs @('-DesktopShortcut', '-StartWithWindows') -EnvOverrides $s8.Env
    $s8LnkOk = (Test-Path -LiteralPath $s8.StartMenuLnk) -and ($shell.CreateShortcut($s8.StartMenuLnk).TargetPath -ieq $s8.InstalledExe)
    $s8UninstOk = (Get-ItemProperty -LiteralPath "$s8Reg\Microsoft\Windows\CurrentVersion\Uninstall\Audriva" -ErrorAction SilentlyContinue).UninstallString -like "*`"$($s8.InstallDir)\Uninstall-Audriva.ps1`"*"
    $s8Uninstall = Invoke-IsolatedScript -ScriptPath (Join-Path $s8Stage 'Uninstall-Audriva.ps1') -ScriptArgs @('-RemoveSettings') -EnvOverrides $s8.Env
    Add-Check 'Install and uninstall handle paths containing spaces' (
        $r8Install.ExitCode -eq 0 -and
        $s8LnkOk -and
        $s8UninstOk -and
        $s8Uninstall.ExitCode -eq 0 -and
        (-not (Test-Path -LiteralPath $s8.InstallDir)) -and
        (-not (Test-Path -LiteralPath $s8.StartMenuLnk)) -and
        (-not (Test-Path -LiteralPath $s8.DesktopLnk))
    ) "$($r8Install.Output)`n$($s8Uninstall.Output)"
}
finally {
    foreach ($p in $startedProcs) {
        if ($p -and -not $p.HasExited) {
            Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
        }
    }
    if (Test-Path -LiteralPath $testRegBase) {
        Remove-Item -LiteralPath $testRegBase -Recurse -Force -ErrorAction SilentlyContinue
    }
    if (-not $KeepTemp -and (Test-Path -LiteralPath $tempRoot)) {
        Remove-Item -LiteralPath $tempRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}

$checks | ForEach-Object {
    if ($_.Passed) {
        Write-Host ("[PASS] " + $_.Name) -ForegroundColor Green
    }
    else {
        Write-Host ("[FAIL] " + $_.Name) -ForegroundColor Red
        if ($_.Details) { Write-Host $_.Details }
    }
}

$failed = @($checks | Where-Object { -not $_.Passed })
Write-Host "`nInstaller QA: $($checks.Count - $failed.Count)/$($checks.Count) passed" -ForegroundColor Cyan
if ($failed.Count -gt 0) { exit 1 }
