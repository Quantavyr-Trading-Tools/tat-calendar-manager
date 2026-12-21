#requires -Version 7.0
param([Parameter(Mandatory)][string]$Destination, [string]$IsccPath)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
function Invoke-ReleaseGit {
    $result = & git -C $root @args
    if ($LASTEXITCODE) { throw "Git failed: $args" }
    $result
}
if (Invoke-ReleaseGit status --porcelain --untracked-files=all) { throw 'Commit or set aside local changes first.' }
$commit = Invoke-ReleaseGit rev-parse HEAD
& "$PSScriptRoot/CheckReleaseSecurity.ps1" -Commit $commit
if ($env:GITHUB_ACTIONS -eq 'true') { $env:GH_TOKEN = $null }
$info = Invoke-ReleaseGit show "HEAD:desktop/AssemblyInfo.cs"
if (($info -join ' ') -notmatch 'AssemblyFileVersion\("(\d+\.\d+\.\d+)\.0"\)') { throw 'Unknown version' }
$v = $Matches[1]
$base = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)
if (Test-Path -LiteralPath $base) { throw 'Choose a new, short output directory.' }
$work = New-Item -ItemType Directory -Path (Join-Path $base 'work')
$stage = New-Item -ItemType Directory -Path (Join-Path $base 'staging')
$zip = Join-Path $stage "TAT-Calendar-Manager-Source-$v.zip"
Invoke-ReleaseGit archive --format=zip --prefix=tat-calendar-manager/ "--output=$zip" $commit
Expand-Archive -LiteralPath $zip -DestinationPath $work
$src = Join-Path $work 'tat-calendar-manager'
& "$src/scripts/CheckSecurity.ps1" -Archive
& "$src/desktop/Build.ps1" -IsccPath $IsccPath -MeasureCoverage -BrowserModules "$root/build/site-tests/node_modules"
& "$src/scripts/CheckRelease.ps1"
$setup = "TAT-Calendar-Manager-Setup-$v.exe"
$bom = "TAT-Calendar-Manager-$v.cdx.json"
$digests = foreach ($name in $setup,$bom,[IO.Path]::GetFileName($zip)) {
    $file = Join-Path $stage $name
    if ($file -ne $zip) { Copy-Item -LiteralPath "$src/dist/desktop/$name" -Destination $file }
    $line = (Get-FileHash -LiteralPath $file).Hash.ToLowerInvariant() + '  ' + $name
    if ($file -ne $zip -and (Get-Content -LiteralPath "$src/dist/desktop/$name.sha256" -Raw).Trim() -ne $line) {
        throw "Digest mismatch for $name"
    }
    Set-Content -LiteralPath "$file.sha256" -Encoding ASCII -Value $line
    $line
}
$notes = Get-Content -LiteralPath "$src/docs/RELEASE-NOTES.md" -Raw
if (!$notes.Contains(" $v ")) { throw 'Update release notes first.' }
$notes += (@('',"Built from $commit.",'','## SHA-256','','~~~text') + $digests + '~~~') -join [Environment]::NewLine
Set-Content -LiteralPath "$stage/RELEASE-NOTES-$v.md" -Value $notes -Encoding utf8
Rename-Item -LiteralPath $stage.FullName -NewName 'release'
Write-Host "Local candidate from $commit ready in $base/release."
