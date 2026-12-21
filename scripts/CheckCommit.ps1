#requires -Version 7.3
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
git diff --cached --check
if ($LASTEXITCODE) { throw 'Fix staged whitespace errors.' }
# Git supplies the actual index, including partial commits. Never stash user edits.
$work = [IO.Directory]::CreateTempSubdirectory('tcm-')
try {
    git checkout-index --all "--prefix=$($work.FullName.Replace('\','/'))/"
    if ($LASTEXITCODE) { throw 'Cannot export staged files.' }
    Push-Location -LiteralPath $work.FullName
    try {
        if (!(Get-Command './desktop/Build.ps1').Parameters.ContainsKey('CommitCheck')) {
            throw 'Stage the build checks together with the hook before committing.'
        }
        & './desktop/Build.ps1' -SkipInstaller -CommitCheck -BrowserModules "$root/build/site-tests/node_modules"
    } finally { Pop-Location }
} finally {
    $target = (Resolve-Path -LiteralPath $work.FullName).Path
    if ($target -ne $work.FullName -or $work.Name -notlike 'tcm-*' -or
        $work.Parent.FullName -ne [IO.Path]::GetTempPath().TrimEnd('\','/')) {
        throw 'Unexpected snapshot path.'
    }
    Remove-Item -LiteralPath $target -Recurse -Force
}
