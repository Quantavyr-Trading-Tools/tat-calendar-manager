#requires -Version 7.3
param([Parameter(Mandatory)][ValidateSet('Plan','Publish','Verify')][string]$Phase)
$ErrorActionPreference = 'Stop'
$repo = 'Quantavyr-Trading-Tools/tat-calendar-manager'
if ($env:GITHUB_REPOSITORY -cne $repo -or $env:GITHUB_REF -cne 'refs/heads/main' -or
    $env:GITHUB_EVENT_NAME -ne 'push' -or $env:GITHUB_SHA -notmatch '^[a-f0-9]{40}$') {
    throw 'Only main pushes in the public project can publish.'
}
function Invoke-GitHub {
    $result = & gh @args
    if ($LASTEXITCODE) { throw "GitHub command failed: $($args[0])" }
    $result
}
function Assert-CurrentMain {
    if ((Invoke-GitHub api "repos/$repo/commits/main" --jq .sha) -ne $env:GITHUB_SHA) {
        throw 'A newer push superseded this run.'
    }
}
Assert-CurrentMain
$info = Get-Content "$PSScriptRoot/../desktop/AssemblyInfo.cs" -Raw
if ($info -notmatch 'AssemblyFileVersion\("(\d+\.\d+\.\d+)\.0"\)') { throw 'Unknown version' }
$v = $Matches[1]
$tag = "v$v"
$names = foreach ($part in "Setup-$v.exe","Source-$v.zip","$v.cdx.json") {
    "TAT-Calendar-Manager-$part"
    "TAT-Calendar-Manager-$part.sha256"
}
function Assert-Assets($Release, $Directory) {
    if ($Release.tag_name -cne $tag -or @($Release.assets).Count -ne 6) { throw 'Unexpected release contents.' }
    foreach ($name in $names) {
        $asset = @($Release.assets | Where-Object name -CEQ $name)
        if ($asset.Count -ne 1 -or $asset[0].state -ne 'uploaded' -or $asset[0].digest -notmatch '^sha256:[a-f0-9]{64}$') {
            throw "Missing or incomplete asset: $name"
        }
        if ($Directory -and $asset[0].digest -ne "sha256:$((Get-FileHash -LiteralPath "$Directory/$name").Hash)") {
            throw "Remote digest mismatch: $name"
        }
    }
}
$tags = @(Invoke-GitHub api --paginate "repos/$repo/releases?per_page=100" --jq '.[] | select(.draft == false) | .tag_name')
foreach ($published in $tags) {
    if ($published -match '^v(\d+\.\d+\.\d+)$' -and [version]$Matches[1] -gt [version]$v) {
        throw 'Refusing a release downgrade.'
    }
}
if ($tags -ccontains $tag) {
    $existing = (Invoke-GitHub api "repos/$repo/releases/tags/$tag") -join [Environment]::NewLine | ConvertFrom-Json
    Assert-Assets $existing $null
    if ($Phase -eq 'Plan') { 'build=false' >> $env:GITHUB_OUTPUT }
    Write-Host "Keeping published $tag unchanged."
    return
}
if ($Phase -eq 'Verify') { throw "Missing public release $tag" }
if (Invoke-GitHub api "repos/$repo/git/matching-refs/tags/$tag" --jq ".[] | select(.ref == ""refs/tags/$tag"") | .ref") {
    throw "Tag $tag already exists without a public release."
}
if (Invoke-GitHub api --paginate "repos/$repo/releases?per_page=100" --jq ".[] | select(.draft and .tag_name == ""$tag"") | .id") {
    throw "Review the existing draft for $tag before retrying."
}
if ($Phase -eq 'Plan') { 'build=true' >> $env:GITHUB_OUTPUT; return }
$directory = "$env:RUNNER_TEMP/tcm/release"
$files = foreach ($name in $names) { (Get-Item -LiteralPath "$directory/$name").FullName }
$notes = "$directory/RELEASE-NOTES-$v.md"
if (!(Get-Content $notes -Raw).Contains("Built from $env:GITHUB_SHA.")) { throw 'Wrong candidate commit.' }
Invoke-GitHub release create $tag --repo $repo --draft --prerelease --target $env:GITHUB_SHA --title "TAT Calendar Manager $v" --notes-file $notes @files
$id = @(Invoke-GitHub api --paginate "repos/$repo/releases?per_page=100" --jq ".[] | select(.draft and .tag_name == ""$tag"") | .id")
if ($id.Count -ne 1 -or $id[0] -notmatch '^\d+$') { throw 'Missing draft id.' }
$draft = (Invoke-GitHub api "repos/$repo/releases/$id") -join [Environment]::NewLine | ConvertFrom-Json
if (!$draft.draft -or $draft.target_commitish -ne $env:GITHUB_SHA) { throw 'Unexpected release draft.' }
Assert-Assets $draft $directory
Assert-CurrentMain
Invoke-GitHub api --method PATCH "repos/$repo/releases/$id" -F draft=false --silent
