#requires -Version 7.0
param([switch]$Archive)
# Offline checks. Never request a URL from a document or execute code from a sample.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$files = @(Get-ChildItem $root -File -Force)
if (!$Archive) { $files = @($files | Where-Object Name -ne '.git') }
$dirs = 'desktop','scripts','site','docs','.github'
if ($Archive) {
    foreach ($d in Get-ChildItem $root -Directory -Force) {
        if ($d.Name -cnotin $dirs) { throw "Unexpected archive directory: $($d.Name)" }
    }
}
foreach ($dir in $dirs) {
    $files += Get-ChildItem (Join-Path $root $dir) -File -Recurse -Force
}
$paths = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
foreach ($f in $files) { [void]$paths.Add($f.FullName); [void]$paths.Add($f.DirectoryName) }
$count = 0
foreach ($file in $files) {
    $name = $file.Name
    if ($name -match '\.(db3?|bak|pem|pfx|key|exe|dll|sqlite|zip|log|pending)$|^\.env') {
        throw "Unexpected source payload: $name"
    }
    if ($file.Extension -eq '.png') { continue }
    $text = [IO.File]::ReadAllText($file.FullName)
    if ($text -match '(?i)[a-z]:[\\/]users[\\/](?!public[\\/])[\w.-]+[\\/]|-----BEGIN (RSA |EC |OPENSSH |DSA |ENCRYPTED )?PRIVATE KEY-----|gh[pousr]_[a-zA-Z0-9]{36}|github_pat_\w{40}') {
        throw "Check for private data in $name"
    }
    if ($file.Extension -eq '.yml') {
        foreach ($use in [regex]::Matches($text,'(?m)^\s*-?\s*uses:\s*(\S+)')) {
            if ($use.Groups[1].Value -cnotmatch '^actions/[\w-]+@[0-9a-f]{40}$') { throw "Unreviewed action in $name" }
        }
        if ($text -match 'pull_request_target|persist-credentials:\s*true') { throw "Unsafe workflow setting in $name" }
    }
    if ($file.Extension -eq '.cs' -and $file.Directory.Name -eq 'desktop') {
        $tree = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($text)
        foreach ($diag in $tree.GetDiagnostics()) {
            if ($diag.Severity -eq 'Error') { throw "$name $diag" }
        }
        foreach ($node in $tree.GetRoot().DescendantNodes()) {
            if ($node -is [Microsoft.CodeAnalysis.CSharp.Syntax.InvocationExpressionSyntax]) {
                $call = $node.Expression.ToString()
                if ($call -match '(^|\.)(Assembly\.Load\w*|NativeLibrary\.Load|BinaryFormatter\.Deserialize|Environment\.Exit)$' -or
                    ($call -match 'Process\.Start$' -and $name -ne 'About.cs')) { throw "Review $call in $name" }
            }
        }
        if ($text -match 'http://|ServerCertificateValidationCallback|AllowAutoRedirect\s*=\s*true') { throw "Review transport in $name" }
        foreach ($url in [regex]::Matches($text,'https://([^/"]+)')) {
            if ($url.Groups[1].Value -notin 'economyfacts.us','www.federalreserve.gov','www.cboe.com','api.github.com','github.com','creativecommons.org') {
                throw "Review new provider in $name"
            }
        }
    }
    if ($file.Extension -notin '.md','.html','.css') { continue }
    $pattern = switch ($file.Extension) {
        '.md' { '\]\(([^)]+)\)' }
        '.html' { '(?:src|href)="([^"]+)"' }
        '.css' { 'url\(["'']?([^)"'']+)' }
    }
    foreach ($match in [regex]::Matches($text,$pattern)) {
        $link = $match.Groups[1].Value
        if ($link -match '^https://') {
            if (![uri]::IsWellFormedUriString($link,'Absolute') -or $match.Value.StartsWith('src=') -or $file.Extension -eq '.css') {
                throw "Invalid or remote resource in $name ($link)"
            }
            continue
        }
        $relative,$anchor = $link -split '#',2
        $target = if (!$relative) { $file.FullName } else {
            [IO.Path]::GetFullPath([uri]::UnescapeDataString($relative),$file.DirectoryName)
        }
        if (!$paths.Contains($target)) { throw "Broken path or case in $name ($link)" }
        if ($anchor) {
            $contents = [IO.File]::ReadAllText($target)
            if ($target.EndsWith('.html')) {
                if (!$contents.Contains('id="'+$anchor+'"')) { throw "Missing $link in $name" }
            } else {
                $ids = foreach ($h in [regex]::Matches($contents,'(?m)^#+ (.+)$')) {
                    $h.Groups[1].Value.Trim().ToLowerInvariant() -replace '[^\p{L}\d _-]','' -replace ' ','-'
                }
                if ($anchor -cnotin $ids) { throw "Missing $link in $name" }
            }
        }
        $count++
    }
}
Write-Host "Checked $count local references, source rules and workflow pins offline."
