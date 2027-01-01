<#
.SYNOPSIS
  Publishes Zipify (self-contained, win-x64) and compiles the branded Inno Setup installer.

.DESCRIPTION
  1. dotnet publish the WPF app to publish\win-x64 (bundles the .NET runtime and the
     native x64\7z.dll so the installed app needs nothing pre-installed).
  2. Regenerate the branded wizard artwork (requires Python + Pillow).
  3. Compile installer\Zipify.iss with Inno Setup's ISCC.

  NOTE: this repo lives under OneDrive, which locks the setup .exe mid-build and makes
  ISCC fail with "EndUpdateResource failed (110)". We therefore compile to a LOCAL output
  folder (outside OneDrive) and copy the finished installer back into installer\Output.

  Requires: .NET 10 SDK, Python+Pillow, and Inno Setup 6 (https://jrsoftware.org/isdl.php).

.EXAMPLE
  powershell -File installer\build-installer.ps1
#>
[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [switch]$SkipPublish,
    [switch]$SkipArt
)

$ErrorActionPreference = "Stop"
$repoRoot   = Split-Path -Parent $PSScriptRoot
$appProj    = Join-Path $repoRoot "src\Zipify.App\Zipify.App.csproj"
$publishDir = Join-Path $repoRoot "publish\win-x64"
$issFile    = Join-Path $PSScriptRoot "Zipify.iss"
$localOut   = Join-Path $env:LOCALAPPDATA "ZipifyBuild"      # outside OneDrive
$projOut    = Join-Path $PSScriptRoot "Output"

if (-not $SkipPublish) {
    Write-Host "==> Publishing (self-contained, win-x64)..." -ForegroundColor Cyan
    if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
    dotnet publish $appProj -c $Configuration -r win-x64 --self-contained true `
        -p:PublishSingleFile=false -o $publishDir
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed." }
}

# Sanity check: the native 7z library must be present for 7z/encrypted archives.
if (-not (Test-Path (Join-Path $publishDir "x64\7z.dll"))) {
    Write-Warning "Native x64\7z.dll not found in publish output; 7z creation would fail at runtime."
}

if (-not $SkipArt) {
    Write-Host "==> Generating branded wizard artwork..." -ForegroundColor Cyan
    python (Join-Path $PSScriptRoot "make_installer_art.py")
    if ($LASTEXITCODE -ne 0) { throw "Artwork generation failed (need Python + Pillow)." }
}

# Locate ISCC: standard installs, then the Antigravity IDE's bundled Inno Setup 6.
$isccCandidates = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles}\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Antigravity IDE\resources\app\node_modules\innosetup\bin\ISCC.exe"
)
$iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
    Write-Warning "Inno Setup (ISCC.exe) was not found. Install it from https://jrsoftware.org/isdl.php."
    Write-Host "The published app is ready at: $publishDir" -ForegroundColor Green
    return
}

Write-Host "==> Compiling installer with $iscc ..." -ForegroundColor Cyan
New-Item -ItemType Directory -Force -Path $localOut | Out-Null
& $iscc "/O$localOut" $issFile
if ($LASTEXITCODE -ne 0) { throw "ISCC failed." }

# Copy the finished installer into the project (copying a completed file into OneDrive is fine).
New-Item -ItemType Directory -Force -Path $projOut | Out-Null
$built = Get-ChildItem $localOut -Filter "ZipifySetup-*.exe" | Sort-Object LastWriteTime | Select-Object -Last 1
Copy-Item $built.FullName $projOut -Force
Write-Host ("==> Done. Installer: {0} ({1:N1} MB)" -f (Join-Path $projOut $built.Name), ($built.Length/1MB)) -ForegroundColor Green
