<#
.SYNOPSIS
  Builds the PMS desktop installer (Windows) from this repository: the same code as the web
  edition, in its desktop build. Free tools only: the .NET SDK, Node.js, electron-builder (NSIS).

.DESCRIPTION
  1. dotnet publish the API, self-contained for win-x64 (no .NET to install on the shop's PC).
  2. npm run build:desktop, copied into the API's wwwroot (the API serves the app itself).
  3. PostgreSQL 17 binaries (fetch-postgres.ps1, pinned SHA-256).
  4. The Electron window and the NSIS installer (src/Desktop, electron-builder).
  The installer lands in build/desktop/installer/PMS-Setup-<version>.exe.

.EXAMPLE
  ./scripts/desktop/build-desktop.ps1
#>
param([switch] $AllowUnpinnedPostgres, [switch] $SkipPostgres)
$ErrorActionPreference = 'Stop'
$repo = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$out = Join-Path $repo 'build\desktop'
$api = Join-Path $out 'api'

Write-Host '== 1/4 API (self-contained, win-x64)'
if (Test-Path $api) { Remove-Item $api -Recurse -Force }
dotnet publish (Join-Path $repo 'src\Backend\PMS.Api\PMS.Api.csproj') -c Release -r win-x64 --self-contained true -o $api
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }

Write-Host '== 2/4 App (desktop build)'
Push-Location (Join-Path $repo 'src\Frontend')
npm ci; if ($LASTEXITCODE -ne 0) { throw 'npm ci failed' }
npm run build:desktop; if ($LASTEXITCODE -ne 0) { throw 'desktop build failed' }
Pop-Location
Copy-Item (Join-Path $repo 'src\Frontend\dist\desktop\browser') (Join-Path $api 'wwwroot') -Recurse -Force

if (-not $SkipPostgres) {
  Write-Host '== 3/4 PostgreSQL'
  & (Join-Path $PSScriptRoot 'fetch-postgres.ps1') -Out (Join-Path $out 'pgsql') -AllowUnpinned:$AllowUnpinnedPostgres
}

Write-Host '== 4/4 Window and installer'
Push-Location (Join-Path $repo 'src\Desktop')
npm ci; if ($LASTEXITCODE -ne 0) { throw 'npm ci failed' }
npm run dist; if ($LASTEXITCODE -ne 0) { throw 'electron-builder failed' }
Pop-Location
Get-ChildItem (Join-Path $out 'installer') -Filter 'PMS-Setup-*.exe' | ForEach-Object { Write-Host "Installer: $($_.FullName)" }
