# Without -PackageOnly use a clean Windows test profile. Never launch the installed application.
param([switch]$PackageOnly)
$ErrorActionPreference = 'Stop'
$root = (Get-Item -LiteralPath $PSScriptRoot).Parent.Parent.FullName
$binary = Join-Path $root 'build\desktop\TAT-Calendar-Manager.exe'
$version = ([version](Get-Item -LiteralPath $binary).VersionInfo.FileVersion).ToString(3)
$setup = Join-Path $root "dist\desktop\TAT-Calendar-Manager-Setup-$version.exe"
$expected = (Get-Content -LiteralPath ($setup + '.sha256') -Raw).Trim()
if ("$((Get-FileHash -LiteralPath $setup).Hash)  $([IO.Path]::GetFileName($setup))" -ne $expected) { throw 'Setup checksum mismatch.' }
$setupVersion = (Get-Item -LiteralPath $setup).VersionInfo.FileVersion.Trim()
if ($setupVersion -ne "$version.0") { throw "Unexpected installer version: $setupVersion" }
Write-Output "Verified installer version $version and SHA-256."
if ($PackageOnly) { return }
$registration = 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{B094EFA7-E15C-48A6-8985-C343B752CF07}_is1'
foreach ($hive in 'HKCU:', 'HKLM:') {
    if (Test-Path -LiteralPath "$hive\$registration") { throw 'Existing installation found. Skipping installer test.' }
}
$testRoot = Join-Path $root ('build\setup-' + [guid]::NewGuid().ToString('N'))
$destination = Join-Path $testRoot 'App'
$installed = Join-Path $destination 'TAT-Calendar-Manager.exe'
$remove = Join-Path $destination 'unins000.exe'
New-Item -ItemType Directory -Path $testRoot | Out-Null
$quiet = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/NOCLOSEAPPLICATIONS')
try {
    foreach ($phase in 'install', 'update') {
        $params = $quiet + @('/NOICONS', '/MERGETASKS="!desktopicon"', "/DIR=""$destination""", "/LOG=""$testRoot\$phase.log""")
        $job = Start-Process -FilePath $setup -ArgumentList $params -WindowStyle Hidden -PassThru -Wait
        if ($job.ExitCode -ne 0) { throw "Setup failed at $phase ($($job.ExitCode)), see $testRoot" }
        $entry = Get-ItemProperty -LiteralPath "HKCU:\$registration"
        if ($entry.DisplayVersion -ne $version) { throw "Unexpected registered version after $phase." }
        if ((Get-FileHash -LiteralPath $installed).Hash -ne (Get-FileHash -LiteralPath $binary).Hash) {
            throw 'Unexpected installed binary.'
        }
        $extra = Get-ChildItem -LiteralPath $destination -Force | Where-Object { $_.Name -notmatch '^(TAT-Calendar-Manager\.exe|unins000\.(exe|dat|msg))$' }
        if ($extra) { throw "Unexpected payload: $extra" }
        Write-Output "Verified $phase and installed binary."
    }
} finally {
    if (Test-Path -LiteralPath $remove -PathType Leaf) {
        $uninstall = Start-Process -FilePath $remove -ArgumentList ($quiet + "/LOG=""$testRoot\uninstall.log""") -WindowStyle Hidden -PassThru -Wait
        if ($uninstall.ExitCode -ne 0) { throw "Uninstall failed. See $testRoot" }
    }
}
if ((Test-Path -LiteralPath $installed) -or (Test-Path -LiteralPath "HKCU:\$registration")) {
    throw 'Uninstall left the binary or its registry entry behind.'
}
Write-Output "Verified uninstall. Logs: $testRoot"
