# Run after Build.ps1 on the Windows machine used to produce the release images.
# WPF rendering can differ across Windows font and theme configurations.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$binary = Join-Path $root 'build/desktop/TAT-Calendar-Manager.exe'
$version = ([version](Get-Item -LiteralPath $binary).VersionInfo.FileVersion).ToString(3)
foreach ($file in 'README.md','INSTALL.md','site/index.html','SECURITY.md','docs/SOURCES.md','CHANGELOG.md','site/images/badge-version.svg','docs/RELEASE-NOTES.md') {
    $text = Get-Content -LiteralPath (Join-Path $root $file) -Raw -Encoding UTF8
    if (!$text.Contains($version)) { throw "Missing $version in $file" }
    if ($file -in 'README.md','INSTALL.md','site/index.html') {
        foreach ($part in "/releases/tag/v$version", "/releases/download/v$version/TAT-Calendar-Manager-Source-$version.zip") {
            if (!$text.Contains($part)) { throw "Missing $part in $file" }
        }
        foreach ($match in [regex]::Matches($text, '(?:/releases/(?:tag|download)/v|/blob/v|TAT-Calendar-Manager-(?:Source|Setup)-)(\d+\.\d+\.\d+)')) {
            if ($match.Groups[1].Value -ne $version) { throw "Stale reference in $file ($match)" }
        }
    }
}
$checker = Get-Content -LiteralPath (Join-Path $root 'site/verify.js') -Raw
if (!$checker.Contains("TAT-Calendar-Manager-Setup-$version.exe'")) { throw 'Update the browser download check.' }
$images = @{
    events = '01-upcoming-events'
    calendar = '02-monthly-calendar'
    rules = '03-trading-rules'
    plan = '07-offline-dates-preview'
    review = '22-review-new-blackout-dates'
    refresh = '32-refresh-calendar'
    about = '33-about-sources'
    strategy = '35-strategy-rules'
}
foreach ($name in $images.Keys) {
    $image = Join-Path $root "site/images/$name.png"
    $render = Join-Path $root "build/desktop/screenshots/1366/$($images[$name]).png"
    if ((Get-FileHash -LiteralPath $image).Hash -ne (Get-FileHash -LiteralPath $render).Hash) {
        throw "Review $image against the current synthetic render $render"
    }
}
Write-Output "Verified $version release references and all $($images.Count) site images."
