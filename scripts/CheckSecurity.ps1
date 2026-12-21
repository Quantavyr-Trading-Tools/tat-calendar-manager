#requires -Version 7.0
param([switch]$Archive)
$ErrorActionPreference = 'Stop'
& "$PSScriptRoot/CheckSource.ps1" -Archive:$Archive
# Audit the locked test dependencies, including development and indirect packages.
npm.cmd audit --prefix "$PSScriptRoot/browser" --package-lock-only --include=dev --ignore-scripts --audit-level=high --registry=https://registry.npmjs.org
if ($LASTEXITCODE) { throw 'Dependency audit failed or found high or critical vulnerabilities.' }
