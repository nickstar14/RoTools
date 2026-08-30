<#
    build-windows.ps1 - RoTools for Windows x64.

    Usage:  pwsh build/build-windows.ps1
    Output: dist/RoTools-<version>-win-x64.exe          portable single file
            dist/RoTools-<version>-win-x64-setup.exe    installer (needs Inno Setup)

    The installer is what the in-app updater downloads, so build both.
    Skip it with -NoInstaller if Inno Setup is not available.
#>
[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [switch]$NoInstaller
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "src/RoTools/RoTools.csproj"
$version = (Get-Content (Join-Path $root "version.txt")).Trim()
$dist = Join-Path $root "dist"
$publish = Join-Path $root "src/RoTools/bin/$Configuration/net10.0/win-x64/publish"

Write-Host "Building RoTools $version for win-x64..." -ForegroundColor Cyan

dotnet publish $project `
    -c $Configuration `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed" }

New-Item -ItemType Directory -Force -Path $dist | Out-Null
$portable = Join-Path $dist "RoTools-$version-win-x64.exe"
Copy-Item (Join-Path $publish "RoTools.exe") $portable -Force
Write-Host ("  portable : {0} ({1} MB)" -f (Split-Path $portable -Leaf),
    [math]::Round((Get-Item $portable).Length / 1MB, 1)) -ForegroundColor Green

if ($NoInstaller) { return }

# ---- installer -------------------------------------------------------------
$candidates = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 7\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 7\ISCC.exe"
)
# Kept to Windows PowerShell 5.1 syntax so the script runs on a stock machine.
$iscc = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
    $command = Get-Command iscc -ErrorAction SilentlyContinue
    if ($command) { $iscc = $command.Source }
}

if (-not $iscc) {
    Write-Warning "Inno Setup (ISCC.exe) not found - skipping the installer."
    Write-Warning "Install it from https://jrsoftware.org/isdl.php, or pass -NoInstaller to silence this."
    return
}

Write-Host "Building the installer with $iscc..." -ForegroundColor Cyan
& $iscc "/DVersion=$version" "/DSourceExe=$portable" (Join-Path $root "installers/windows/RoTools.iss") | Out-Null
if ($LASTEXITCODE -ne 0) { throw "ISCC failed" }

$setup = Join-Path $dist "RoTools-$version-win-x64-setup.exe"
Write-Host ("  installer: {0} ({1} MB)" -f (Split-Path $setup -Leaf),
    [math]::Round((Get-Item $setup).Length / 1MB, 1)) -ForegroundColor Green
