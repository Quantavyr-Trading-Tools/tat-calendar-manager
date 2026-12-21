$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
& (Join-Path $root 'scripts/CheckSecurity.ps1')
& (Join-Path $root 'scripts/CheckSite.ps1')
& (Join-Path $root 'desktop/Build.ps1') -SkipInstaller
& (Join-Path $root 'scripts/New-Sbom.ps1')
