# Run in a separate pwsh process. All GitHub responses and assets are synthetic.
#requires -Version 7.3
$ErrorActionPreference = 'Stop'
$env:GITHUB_REPOSITORY = 'Quantavyr-Trading-Tools/tat-calendar-manager'
$env:GITHUB_EVENT_NAME = 'push'
$env:GITHUB_REF = 'refs/heads/main'
$env:GITHUB_SHA = 'a' * 40
$env:RUNNER_TEMP = [IO.Directory]::CreateTempSubdirectory('publication-').FullName
$env:GITHUB_OUTPUT = "$env:RUNNER_TEMP/outputs"
$folder = New-Item -ItemType Directory "$env:RUNNER_TEMP/tcm/release"
$version = [regex]::Match((Get-Content "$PSScriptRoot/../desktop/AssemblyInfo.cs" -Raw),'AssemblyFileVersion\("(\d+\.\d+\.\d+)').Groups[1].Value
$fixtureTag = "v$version"
Set-Content "$folder/RELEASE-NOTES-$version.md" "Built from $env:GITHUB_SHA."
$assets = foreach ($part in "Setup-$version.exe","Source-$version.zip","$version.cdx.json") {
    foreach ($suffix in '','.sha256') {
        $filename = "TAT-Calendar-Manager-$part$suffix"
        Set-Content "$folder/$filename" 'fixture'
        @{name=$filename; state='uploaded'; digest="sha256:$((Get-FileHash "$folder/$filename").Hash)"}
    }
}
$fixture = @{tag_name=$fixtureTag; assets=$assets; target_commitish=$env:GITHUB_SHA; draft=$true}
$state = @{main=$env:GITHUB_SHA; tag=$null; created=0; published=0}
function gh {
    $global:LASTEXITCODE = 0
    switch -Regex ($args -join ' ') {
        '/commits/main' { return $state.main }
        '/git/matching-refs/' { return $state.ref }
        'select\(.draft == false' { return $state.tag }
        'select\(.draft and' { if ($state.created) { return '42' }; return }
        '^release create ' { $state.created++; return }
        '^api --method PATCH ' { $state.published++; $state.tag=$fixtureTag; $fixture.draft=$false; return }
        '/releases/(tags/|42)' { return ($fixture | ConvertTo-Json -Depth 5) }
        default { throw "Unexpected GitHub request: $args" }
    }
}
function Assert-Blocked($phaseName,$reason) {
    try { & "$PSScriptRoot/PublishMain.ps1" -Phase $phaseName }
    catch { if ($_.Exception.Message -like "$reason*") { return }; throw }
    throw "Expected block: $reason"
}
$scriptPath = "$PSScriptRoot/PublishMain.ps1"
$state.main = 'b' * 40
Assert-Blocked Plan 'A newer push'
$state.main = $env:GITHUB_SHA
$state.tag = 'v999.0.0'
Assert-Blocked Plan 'Refusing'
$state.tag = $null
Assert-Blocked Verify 'Missing public'
$state.ref = 'occupied'
Assert-Blocked Plan 'Tag '
$state.ref = $null
& $scriptPath -Phase Plan
if ((Get-Content $env:GITHUB_OUTPUT) -ne 'build=true') { throw 'Expected a new release' }
$good = $assets[0].digest
$assets[0].digest = 'sha256:' + ('0' * 64)
Assert-Blocked Publish 'Remote digest mismatch'
Assert-Blocked Plan 'Review the existing draft'
if ($state.published) { throw 'Published an invalid package' }
$state.created = 0
$assets[0].digest = $good
& $scriptPath -Phase Publish
& $scriptPath -Phase Verify
& $scriptPath -Phase Plan
& $scriptPath -Phase Publish
if ((Get-Content $env:GITHUB_OUTPUT -Tail 1) -ne 'build=false' -or $state.created -ne 1 -or $state.published -ne 1) {
    throw 'Existing release was not preserved'
}
$fixture.assets = $assets[0..4]
Assert-Blocked Verify 'Unexpected release contents'
Write-Host 'Offline publication tests passed.'
