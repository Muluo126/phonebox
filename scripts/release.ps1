<# Dispatch the gated GitHub Actions release workflow for the current main commit. #>
param([switch]$Draft, [switch]$Publish, [switch]$SkipMacosArm64 = $true)
$ErrorActionPreference = 'Stop'
if ($Draft -and $Publish) { throw 'Choose either -Draft or -Publish' }
$root = Split-Path $PSScriptRoot
python (Join-Path $root 'tools/check-release.py')
if ($LASTEXITCODE) { throw 'Release metadata check failed' }
if (git -C $root status --porcelain) { throw 'Commit and push the reviewed changes first' }
$local = git -C $root rev-parse HEAD
$remote = ((git -C $root ls-remote origin refs/heads/main) -split '\s+')[0]
if ($LASTEXITCODE -or $local -ne $remote) { throw 'HEAD must match the published main branch' }
$originUrl = git -C $root remote get-url origin
if ($LASTEXITCODE -or $originUrl -notmatch 'github\.com[:/](?<repo>[^/]+/[^/]+?)(?:\.git)?$') { throw 'origin must be a GitHub repository' }
$releaseRepo = $Matches.repo
$version = ([xml](Get-Content -LiteralPath (Join-Path $root 'agent/PhoneBox.Agent/PhoneBox.Agent.csproj') -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
gh workflow run release.yml --repo $releaseRepo --ref main -f ('version=' + $version) -f ('draft=' + (-not $Publish.IsPresent).ToString().ToLowerInvariant()) -f ('skip_macos_arm64=' + $SkipMacosArm64.IsPresent.ToString().ToLowerInvariant())
if ($LASTEXITCODE) { throw 'Release workflow dispatch failed' }
Write-Host 'Release dispatched. Follow the workflow and complete docs/RELEASING.md.'
