<#
.SYNOPSIS
  Publish a new Zipify release to GitHub. Installed copies then auto-update to it.

.DESCRIPTION
  This is the "send an update from here" button. It:
    1. Downloads the previous release from GitHub (so Velopack can build a small delta).
    2. Publishes Zipify self-contained (win-x64) with the given version baked into the binary.
    3. Packs a Velopack release (full + delta + Setup.exe) at that version.
    4. Uploads and publishes it as a GitHub Release.

  Every installed copy checks the repo on launch and silently updates on next close.

.PREREQUISITES
  * UpdateConfig.DefaultUpdateUrl (src\Zipify.App\Services\UpdateConfig.cs) must point at the
    same repo as -RepoUrl, so shipped copies know where to look.
  * A GitHub Personal Access Token with 'repo' scope, in the GITHUB_TOKEN environment variable
    (or passed via -Token). It is never written to disk or printed.

.EXAMPLE
  $env:GITHUB_TOKEN = "ghp_xxx"
  powershell -File installer\publish-update.ps1 -Version 1.0.1 -RepoUrl https://github.com/me/Zipify

.EXAMPLE
  # First release ever (no prior release to delta against):
  powershell -File installer\publish-update.ps1 -Version 1.0.0 -RepoUrl https://github.com/me/Zipify -First
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)] [string]$Version,
    [string]$RepoUrl = $env:ZIPIFY_REPO_URL,
    [string]$Token   = $env:GITHUB_TOKEN,
    [string]$ReleaseNotes,
    [switch]$First,          # skip the "download previous release" step
    [switch]$Prerelease
)

$ErrorActionPreference = "Stop"
$repoRoot   = Split-Path -Parent $PSScriptRoot
$appProj    = Join-Path $repoRoot "src\Zipify.App\Zipify.App.csproj"
$publishDir = Join-Path $repoRoot "publish\win-x64"
$releaseDir = Join-Path $env:LOCALAPPDATA "ZipifyBuild\releases"   # local (not OneDrive) to avoid file locks
$icon       = Join-Path $repoRoot "src\Zipify.App\Assets\zipify.ico"
$splash     = Join-Path $PSScriptRoot "velopack-splash.png"

if (-not $RepoUrl) { throw "Provide -RepoUrl (or set ZIPIFY_REPO_URL). e.g. https://github.com/me/Zipify" }
if (-not $Token)   { throw "Provide a GitHub token in GITHUB_TOKEN (or -Token) with 'repo' scope." }

# Locate vpk (installed as a dotnet global tool).
$vpk = (Get-Command vpk -ErrorAction SilentlyContinue).Source
if (-not $vpk) { $vpk = Join-Path $env:USERPROFILE ".dotnet\tools\vpk.exe" }
if (-not (Test-Path $vpk)) { throw "vpk not found. Install it with: dotnet tool install -g vpk" }

New-Item -ItemType Directory -Force -Path $releaseDir | Out-Null

if (-not $First) {
    Write-Host "==> [1/4] Downloading previous release for delta..." -ForegroundColor Cyan
    & $vpk download github -o $releaseDir --repoUrl $RepoUrl --token $Token
    if ($LASTEXITCODE -ne 0) { Write-Warning "download step failed (ok if this is the first release); continuing." }
}

Write-Host "==> [2/4] Publishing self-contained win-x64 at version $Version..." -ForegroundColor Cyan
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
dotnet publish $appProj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false `
    -p:Version=$Version -o $publishDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed." }
if (-not (Test-Path (Join-Path $publishDir "x64\7z.dll"))) { Write-Warning "native x64\7z.dll missing in publish output." }

Write-Host "==> [3/4] Packing Velopack release $Version..." -ForegroundColor Cyan
$packArgs = @(
    "pack", "-u", "Zipify", "-v", $Version, "-r", "win-x64",
    "-p", $publishDir, "-e", "Zipify.exe", "-o", $releaseDir,
    "--packTitle", "Zipify", "--packAuthors", "TreeLabs",
    "-i", $icon, "-s", $splash, "--splashProgressColor", "#27B673"
)
# vpk's --releaseNotes takes a FILE path, so write the supplied text to a temp markdown file.
$notesFile = $null
if ($ReleaseNotes) {
    $notesFile = Join-Path ([IO.Path]::GetTempPath()) "zipify-notes-$Version.md"
    Set-Content -Path $notesFile -Value $ReleaseNotes -Encoding UTF8
    $packArgs += @("--releaseNotes", $notesFile)
}
& $vpk @packArgs
if ($notesFile -and (Test-Path $notesFile)) { Remove-Item $notesFile -Force -ErrorAction SilentlyContinue }
if ($LASTEXITCODE -ne 0) { throw "vpk pack failed." }

Write-Host "==> [4/4] Uploading + publishing GitHub Release v$Version..." -ForegroundColor Cyan
$uploadArgs = @(
    "upload", "github", "-o", $releaseDir,
    "--repoUrl", $RepoUrl, "--token", $Token,
    "--publish", "--merge",
    "--releaseName", "Zipify $Version", "--tag", "v$Version"
)
if ($Prerelease) { $uploadArgs += "--pre" }
& $vpk @uploadArgs
if ($LASTEXITCODE -ne 0) { throw "vpk upload failed." }

Write-Host "==> Done. Published Zipify $Version. Installed copies will update automatically." -ForegroundColor Green
Write-Host "    First-time users install from the release's Zipify-win-Setup.exe." -ForegroundColor Green
