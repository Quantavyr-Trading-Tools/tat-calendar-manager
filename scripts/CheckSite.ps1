#requires -Version 7.0
param([switch]$SyncVersion)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$info = Get-Content "$root/desktop/AssemblyInfo.cs" -Raw
if ($info -notmatch 'AssemblyFileVersion\("(\d+\.\d+\.\d+)\.0"\)') { throw 'Unknown app version' }
$v = $Matches[1]
$path = "$root/site/index.html"
$html = Get-Content $path -Raw
if ($html -notmatch '"softwareVersion": "(\d+\.\d+\.\d+)"') { throw 'Missing softwareVersion' }
$old = $Matches[1]
if ($SyncVersion -and $old -ne $v) {
    # Preserve migration instructions and third-party version numbers.
    $html = $html -creplace ('(TAT Calendar Manager |[Bb]eta |"softwareVersion": "|name="version" value="|/v|TAT-Calendar-Manager-(?:Setup-|Source-)?)(?:' + [regex]::Escape($old) + ')(?!\d)'), ('${1}' + $v)
    Set-Content $path $html -NoNewline -Encoding utf8
}
$repo = 'https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager'
$base = "$repo/releases/download/v$v"
foreach ($asset in "Setup-$v.exe","Source-$v.zip","$v.cdx.json") {
    foreach ($suffix in '','.sha256') {
        $url = "$base/TAT-Calendar-Manager-$asset$suffix"
        if (!$html.Contains('href="' + $url + '"')) { throw "Missing $url" }
    }
}
foreach ($part in ('"softwareVersion": "' + $v + '"'), "Beta $v", "beta $v ", "Manager $v ·", ('name="version" value="' + $v + '"'), "$repo/releases/tag/v$v") {
    if (!$html.Contains($part)) { throw "Missing $part" }
}
foreach ($file in 'README.md','site/index.html','docs/RELEASE-NOTES.md','INSTALL.md') {
    $text = Get-Content "$root/$file" -Raw
    foreach ($link in [regex]::Matches($text,'/(?:releases/(?:tag|download)|blob)/v(\d+\.\d+\.\d+)')) {
        if ($link.Groups[1].Value -ne $v) { throw "Stale reference in $file" }
    }
    if ($file -eq 'docs/RELEASE-NOTES.md' -and !$text.Contains('We have not verified trade suppression or LIVE behavior.')) {
        throw "Review trading risk disclosure in $file"
    }
}
foreach ($link in [regex]::Matches($html, 'href="' + [regex]::Escape("$repo/blob/v$v/") + '([^"#]+)(?:#([^"]+))?"')) {
    $target = Join-Path $root $link.Groups[1].Value
    if (!(Test-Path -LiteralPath $target -PathType Leaf)) { throw "Missing $target" }
    if ($link.Groups[2].Success) {
        $ids = foreach ($h in [regex]::Matches((Get-Content $target -Raw),'(?m)^#+ (.+)$')) {
            $h.Groups[1].Value.Trim().ToLowerInvariant() -replace '[^\p{L}\d _-]','' -replace ' ','-'
        }
        if ($link.Groups[2].Value -cnotin $ids) { throw "Missing anchor $link" }
    }
}
Write-Output "Checked site metadata, documentation links and six release URLs for $v."
