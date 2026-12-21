param([string]$IsccPath)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
& (Join-Path $root 'scripts/CheckSecurity.ps1')
& (Join-Path $root 'desktop/Build.ps1') -IsccPath $IsccPath
& (Join-Path $root 'desktop/tests/CheckInstaller.ps1') -PackageOnly
& (Join-Path $root 'scripts/New-Sbom.ps1')
