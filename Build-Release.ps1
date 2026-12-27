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

Write-Host ''
Write-Host 'Audriva release build complete:' -ForegroundColor Green
Write-Host $exe
Write-Host "SHA-256 : $hash"
Write-Host "Hashfile: $hashFile"
Write-Host 'Requires the .NET 10 Desktop Runtime (x64).'
Write-Host 'This release does not create application diagnostic logs.'
