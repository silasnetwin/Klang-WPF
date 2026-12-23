#requires -Version 7.0
<#
.SYNOPSIS
    Verifies that every released version appears on the public changelog site.

.DESCRIPTION
    Reads the data-version attributes of site/changelog/index.html and compares them with
    the v* git tags. Fails when a release is missing, a version appears twice, or
    the newest release is not the first entry. The Pages deployment and the pull
    request validation run this, so the changelog can never silently drop a release.
#>
param([string]$Site = 'site/changelog/index.html')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$sitePath = if ([IO.Path]::IsPathRooted($Site)) { $Site } else { Join-Path $root $Site }
if (!(Test-Path -LiteralPath $sitePath)) { throw "Changelog site not found: $sitePath" }

$html = Get-Content -LiteralPath $sitePath -Raw
$onSite = @([regex]::Matches($html, 'data-version="(?<version>[0-9]+(?:\.[0-9]+)+)"') | ForEach-Object { $_.Groups['version'].Value })
$tags = @(git -C $root tag --list 'v*' | ForEach-Object { $_.TrimStart('v') } | Sort-Object -Unique)
if ($tags.Count -eq 0) { throw 'No v* release tags found. Fetch tags first (git fetch --tags).' }

$failures = [System.Collections.Generic.List[string]]::new()
$missing = @($tags | Where-Object { $onSite -notcontains $_ })
if ($missing.Count -gt 0) { $failures.Add("Releases missing from the changelog site: $($missing -join ', ')") }
$duplicates = @($onSite | Group-Object | Where-Object Count -gt 1 | ForEach-Object Name)
if ($duplicates.Count -gt 0) { $failures.Add("Versions listed more than once: $($duplicates -join ', ')") }
$newest = $tags | Sort-Object { [version]$_ } | Select-Object -Last 1
$first = if ($onSite.Count -gt 0) { $onSite[0] } else { '' }
if ($first -ne $newest) { $failures.Add("The newest release ($newest) must be the first entry on the site (found '$first').") }

if ($failures.Count -gt 0) {
    foreach ($failure in $failures) {
        if ($env:GITHUB_ACTIONS -eq 'true') { Write-Host "::error::$failure" }
        Write-Host "FAIL: $failure"
    }
    exit 1
}
Write-Host "Changelog check passed: $($tags.Count) released versions on the site, newest $newest first."

