# Rebuild the three digests from the reviewed local sources without fetching market data.
$ErrorActionPreference = 'Stop'
$root = (Get-Item -LiteralPath $PSScriptRoot).Parent.Parent.FullName
$review = Get-Content -LiteralPath (Join-Path $root 'docs/source-review.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$groups = @{
    fed = @('decision', 'first', 'strategy')
    market = @('closed', 'short')
    bls = @('cpi', 'jobs')
}
$sourceNames = @($review.sources.PSObject.Properties.Name)
if ($sourceNames.Count -ne $groups.Count) { throw 'Unexpected number of reviewed sources.' }
$calendar = @{}
foreach ($line in (Get-Content -LiteralPath (Join-Path $root 'desktop/termine.txt') -Encoding UTF8)) {
    $parts = $line.Split('|')
    if ($parts.Length -ne 4 -or $calendar.ContainsKey($parts[0])) { throw 'Invalid event series.' }
    $calendar[$parts[0]] = $parts[3].Split(' ')
}
$sha = [System.Security.Cryptography.SHA256]::Create()
try {
    foreach ($name in $groups.Keys) {
        if ($sourceNames -cnotcontains $name) { throw "Missing reviewed source ($name)." }
        $extract = [ordered]@{}
        foreach ($key in $groups[$name]) {
            if (-not $calendar.ContainsKey($key)) { throw "Missing event series ($key)." }
            $extract[$key] = $calendar[$key]
            $calendar.Remove($key)
        }
        $json = ConvertTo-Json -InputObject $extract -Compress
        $digest = [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($json))).Replace('-', '')
        if ($digest -ne $review.sources.$name.sha256) { throw "Calendar differs from reviewed data ($name)." }
    }
    if ($calendar.Count -ne 0) { throw 'Unknown event series.' }
} finally { $sha.Dispose() }
Write-Output "Calendar verified: Fed, US options rules, BLS ($($review.reviewed))."
