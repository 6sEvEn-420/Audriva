$ErrorActionPreference = 'Stop'

$project = Join-Path $PSScriptRoot 'src\Audriva\Audriva.csproj'
$output = Join-Path $PSScriptRoot 'artifacts\win-x64'

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'The .NET 10 SDK is required. Install it from https://dotnet.microsoft.com/download/dotnet/10.0 and rerun this script.'
}

$sdkVersion = (& dotnet --version).Trim()
if (-not $sdkVersion.StartsWith('10.')) {
    throw "This project targets .NET 10. Current SDK: $sdkVersion. Install the .NET 10 SDK and rerun this script."
}

$running = Get-Process -Name 'Audriva' -ErrorAction SilentlyContinue
if ($running) {
    throw 'Audriva is still running. Exit it from the notification-area tray menu, then rerun Build-Release.ps1.'
}

New-Item -ItemType Directory -Force -Path $output | Out-Null
Get-ChildItem -LiteralPath $output -Force -ErrorAction SilentlyContinue |
    Remove-Item -Recurse -Force -ErrorAction SilentlyContinue

& dotnet publish $project -c Release -r win-x64 --self-contained false `
    -p:PublishSingleFile=true `
    -p:EnableCompressionInSingleFile=false `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    -o $output

if ($LASTEXITCODE -ne 0) {
    throw 'Build failed. See the compiler output above.'
}

$exe = Join-Path $output 'Audriva.exe'
if (-not (Test-Path $exe)) {
    throw "Build completed but the expected executable was not found: $exe"
}

$hash = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash.ToLowerInvariant()
$hashFile = Join-Path $output 'Audriva.exe.sha256'
Set-Content -LiteralPath $hashFile -Value "$hash  Audriva.exe" -Encoding Ascii -NoNewline

$projectText = Get-Content -LiteralPath $project -Raw -Encoding UTF8
if ($projectText -notmatch '<Version>\s*([^<]+?)\s*</Version>') {
    throw 'Could not read <Version> from Audriva.csproj.'
}
$version = $Matches[1]

$installer = Join-Path $PSScriptRoot 'Install-Audriva.ps1'
$uninstaller = Join-Path $PSScriptRoot 'Uninstall-Audriva.ps1'
$zip = Join-Path $output "Audriva-$version.zip"
foreach ($file in @($exe, $hashFile, $installer, $uninstaller)) {
    if (-not (Test-Path -LiteralPath $file)) {
        throw "Release bundle is missing a required file: $file"
    }
}

$installHashFile = Join-Path $output 'Install-Audriva.ps1.sha256'
$uninstallHashFile = Join-Path $output 'Uninstall-Audriva.ps1.sha256'
$installHash = (Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash.ToLowerInvariant()
$uninstallHash = (Get-FileHash -LiteralPath $uninstaller -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -LiteralPath $installHashFile -Value "$installHash  Install-Audriva.ps1" -Encoding Ascii -NoNewline
Set-Content -LiteralPath $uninstallHashFile -Value "$uninstallHash  Uninstall-Audriva.ps1" -Encoding Ascii -NoNewline

$bundleFiles = @($exe, $hashFile, $installer, $installHashFile, $uninstaller, $uninstallHashFile)

Compress-Archive -LiteralPath $bundleFiles -DestinationPath $zip -Force

Add-Type -AssemblyName System.IO.Compression.FileSystem
$expected = @('Audriva.exe', 'Audriva.exe.sha256', 'Install-Audriva.ps1', 'Install-Audriva.ps1.sha256', 'Uninstall-Audriva.ps1', 'Uninstall-Audriva.ps1.sha256')
$archive = [System.IO.Compression.ZipFile]::OpenRead($zip)
try {
    $entries = @($archive.Entries | ForEach-Object { $_.FullName })
}
finally {
    $archive.Dispose()
}
$missing = @($expected | Where-Object { $_ -notin $entries })
if ($missing.Count -gt 0 -or $entries.Count -ne $expected.Count) {
    throw "Release zip contents are unexpected. Found: $($entries -join ', ')"
}

Write-Host ''
Write-Host 'Audriva release build complete:' -ForegroundColor Green
Write-Host $exe
Write-Host "SHA-256 : $hash"
Write-Host "Hashfiles: $hashFile, $installHashFile, $uninstallHashFile"
Write-Host "Zip     : $zip"
Write-Host 'Requires the .NET 10 Desktop Runtime (x64).'
Write-Host 'This release does not create application diagnostic logs.'
