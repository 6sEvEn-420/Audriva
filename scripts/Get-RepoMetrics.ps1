[CmdletBinding()]
param(
    [string]$Repository = '6sEvEn-420/Audriva',
    [string]$Token = $env:GITHUB_TOKEN,
    [switch]$AsJson
)

$ErrorActionPreference = 'Stop'

function Invoke-GitHub {
    param([string]$Path)

    $headers = @{
        'Accept'               = 'application/vnd.github+json'
        'User-Agent'           = 'Audriva-metrics'
        'X-GitHub-Api-Version' = '2022-11-28'
    }
    if (-not [string]::IsNullOrWhiteSpace($Token)) {
        $headers['Authorization'] = "Bearer $Token"
    }

    Invoke-RestMethod -Uri "https://api.github.com$Path" -Headers $headers -Method Get
}

function Expand-Items {
    param($Value)

    if ($null -eq $Value) { return }
    if ($Value -is [System.Array]) {
        foreach ($entry in $Value) { Expand-Items $entry }
    }
    else {
        Write-Output $Value
    }
}

function Get-GitHubItems {
    param([string]$Path)

    $items = @()
    for ($page = 1; $page -le 20; $page++) {
        $separator = if ($Path.Contains('?')) { '&' } else { '?' }
        $raw = Invoke-GitHub "$Path${separator}per_page=100&page=$page"
        $batch = @(Expand-Items $raw)
        if ($batch.Count -eq 0) { break }
        $items += $batch
        if ($batch.Count -lt 100) { break }
    }
    return $items
}

function Test-HasLabel {
    param($Item, [string]$Name)
    if ($null -eq $Item.labels) { return $false }
    foreach ($label in $Item.labels) {
        if ($label.name -eq $Name) { return $true }
    }
    return $false
}

$owner = ($Repository -split '/')[0]
$repo = Invoke-GitHub "/repos/$Repository"

$openPrItems = @(Get-GitHubItems "/repos/$Repository/pulls?state=open")
$closedPrItems = @(Get-GitHubItems "/repos/$Repository/pulls?state=closed")
$issueItems = @(Get-GitHubItems "/repos/$Repository/issues?state=all")
$releases = @(Get-GitHubItems "/repos/$Repository/releases")

$realIssues = @($issueItems | Where-Object { $null -eq $_.pull_request })
$openIssues = @($realIssues | Where-Object { $_.state -eq 'open' })
$goodFirst = @($openIssues | Where-Object { Test-HasLabel $_ 'good first issue' })
$helpWanted = @($openIssues | Where-Object { Test-HasLabel $_ 'help wanted' })
$hardwareTest = @($openIssues | Where-Object { Test-HasLabel $_ 'needs hardware test' })

$mergedPulls = @($closedPrItems | Where-Object { $null -ne $_.merged_at })
$outsideMerged = @($mergedPulls | Where-Object { $_.user.login -ne $owner })
$outsideAuthors = @($outsideMerged | ForEach-Object { $_.user.login } | Sort-Object -Unique)

$latestRelease = $releases | Select-Object -First 1
$latestDownloads = 0
if ($null -ne $latestRelease) {
    $latestDownloads = ($latestRelease.assets | Measure-Object -Property download_count -Sum).Sum
    if ($null -eq $latestDownloads) { $latestDownloads = 0 }
}
$allDownloads = 0
foreach ($release in $releases) {
    $sum = ($release.assets | Measure-Object -Property download_count -Sum).Sum
    if ($null -ne $sum) { $allDownloads += [int64]$sum }
}

$snapshot = [ordered]@{
    captured_utc        = (Get-Date).ToUniversalTime().ToString('yyyy-MM-dd HH:mm')
    repository          = $Repository
    latest_release      = if ($null -ne $latestRelease) { $latestRelease.tag_name } else { 'none' }
    latest_downloads    = [int64]$latestDownloads
    total_downloads     = [int64]$allDownloads
    stars               = $repo.stargazers_count
    forks               = $repo.forks_count
    watchers            = $repo.subscribers_count
    open_issues         = $openIssues.Count
    open_prs            = $openPrItems.Count
    open_good_first     = $goodFirst.Count
    open_help_wanted    = $helpWanted.Count
    open_hardware_test  = $hardwareTest.Count
    merged_prs          = $mergedPulls.Count
    outside_merged_prs  = $outsideMerged.Count
    outside_authors     = ($outsideAuthors -join ', ')
}

if ($AsJson) {
    $snapshot | ConvertTo-Json -Depth 5
    return
}

Write-Output '# Audriva repository snapshot'
Write-Output ''
Write-Output "Captured: $($snapshot.captured_utc) UTC"
Write-Output ''
Write-Output '| Metric | Value |'
Write-Output '| --- | --- |'
Write-Output "| Latest release | $($snapshot.latest_release) |"
Write-Output "| Latest release downloads | $($snapshot.latest_downloads) |"
Write-Output "| Total release downloads | $($snapshot.total_downloads) |"
Write-Output "| Stars | $($snapshot.stars) |"
Write-Output "| Forks | $($snapshot.forks) |"
Write-Output "| Watchers | $($snapshot.watchers) |"
Write-Output "| Open issues | $($snapshot.open_issues) |"
Write-Output "| Open pull requests | $($snapshot.open_prs) |"
Write-Output "| Open good-first issues | $($snapshot.open_good_first) |"
Write-Output "| Open help-wanted issues | $($snapshot.open_help_wanted) |"
Write-Output "| Open hardware-test issues | $($snapshot.open_hardware_test) |"
Write-Output "| Merged pull requests | $($snapshot.merged_prs) |"
Write-Output "| Merged PRs by outside authors | $($snapshot.outside_merged_prs) |"
if ($snapshot.outside_authors) {
    Write-Output "| Outside authors with merged PRs | $($snapshot.outside_authors) |"
}
