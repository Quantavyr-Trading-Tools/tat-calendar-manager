#requires -Version 7.0
param([Parameter(Mandatory)][ValidatePattern('^[0-9a-f]{40}$')][string]$Commit)
$ErrorActionPreference = 'Stop'
function Read-RepositoryData([string]$Path) {
    $json = gh api --hostname github.com "repos/Quantavyr-Trading-Tools/tat-calendar-manager/$Path"
    if ($LASTEXITCODE -or !$json) { throw "Cannot verify $Path" }
    ($json -join "`n") | ConvertFrom-Json
}
if ((Read-RepositoryData 'commits/main').sha -ne $Commit) { throw 'Release requires the current main commit.' }
$runs = Read-RepositoryData "actions/workflows/desktop.yml/runs?branch=main&event=push&head_sha=$Commit"
if ($runs.workflow_runs[0].conclusion -ne 'success') { throw 'Windows checks missing or unsuccessful.' }
$analyses = Read-RepositoryData 'code-scanning/analyses?ref=refs/heads/main&tool_name=CodeQL'
foreach ($language in 'actions','csharp','javascript-typescript') {
    $scan = $analyses | Where-Object category -eq "/language:$language" | Select-Object -First 1
    if ($scan.commit_sha -ne $Commit -or $scan.error) { throw "Missing or failed CodeQL analysis for $language" }
}
foreach ($query in 'secret-scanning/alerts?state=open',
    'dependabot/alerts?state=open&severity=high,critical',
    'code-scanning/alerts?state=open&ref=refs/heads/main&severity=high',
    'code-scanning/alerts?state=open&ref=refs/heads/main&severity=critical') {
    if (Read-RepositoryData $query) { throw "Unresolved security alerts at $query" }
}
Write-Output "GitHub release checks passed for $Commit"
