<#
.SYNOPSIS
  Downloads the official PostgreSQL 17 binaries for Windows (EDB zip, PostgreSQL license) and keeps
  only what the desktop edition runs: bin, lib, share. No pgAdmin, no docs, no installer.

.DESCRIPTION
  The version and its SHA-256 are pinned in postgres-windows.json beside this script. When a version
  has no pinned hash yet, the script prints the hash it downloaded and fails, so a person checks it
  against EDB's site and pins it: a binary that ships to shops is never taken on trust.

.EXAMPLE
  ./scripts/desktop/fetch-postgres.ps1 -Out build/desktop/pgsql
#>
param(
  [Parameter(Mandatory = $true)] [string] $Out,
  [string] $Pin = (Join-Path $PSScriptRoot 'postgres-windows.json'),
  # CI's first run with a new version: download, print the hash, and continue without pinning.
  [switch] $AllowUnpinned
)
$ErrorActionPreference = 'Stop'
$pinned = Get-Content $Pin -Raw | ConvertFrom-Json
$version = $pinned.version
$url = "https://get.enterprisedb.com/postgresql/postgresql-$version-windows-x64-binaries.zip"
$zip = Join-Path ([IO.Path]::GetTempPath()) "postgresql-$version.zip"

Write-Host "Downloading PostgreSQL $version for Windows from $url"
Invoke-WebRequest -Uri $url -OutFile $zip -UseBasicParsing
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
Write-Host "SHA-256: $hash"
if ([string]::IsNullOrWhiteSpace($pinned.sha256)) {
  if (-not $AllowUnpinned) { throw "PostgreSQL $version has no pinned SHA-256 in $Pin. Check $hash against EDB and pin it." }
  Write-Warning "PostgreSQL $version is not pinned yet: pin sha256 = $hash in $Pin."
} elseif ($pinned.sha256.ToLowerInvariant() -ne $hash) {
  throw "PostgreSQL $version's download doesn't match the pinned SHA-256 ($($pinned.sha256)). Refusing to package it."
}

$unpacked = Join-Path ([IO.Path]::GetTempPath()) "pgsql-$version"
if (Test-Path $unpacked) { Remove-Item $unpacked -Recurse -Force }
Expand-Archive $zip -DestinationPath $unpacked
$root = Join-Path $unpacked 'pgsql'
if (Test-Path $Out) { Remove-Item $Out -Recurse -Force }
New-Item -ItemType Directory -Path $Out | Out-Null
foreach ($part in 'bin', 'lib', 'share') { Copy-Item (Join-Path $root $part) (Join-Path $Out $part) -Recurse }
# What the desktop edition never runs: the GUI admin tool and the stack builder.
foreach ($drop in 'pgAdmin 4', 'stackbuilder.exe') {
  $path = Join-Path (Join-Path $Out 'bin') $drop
  if (Test-Path $path) { Remove-Item $path -Recurse -Force }
}
Copy-Item (Join-Path $root 'LICENSE*') $Out -ErrorAction SilentlyContinue
Write-Host "PostgreSQL $version ready in $Out"
