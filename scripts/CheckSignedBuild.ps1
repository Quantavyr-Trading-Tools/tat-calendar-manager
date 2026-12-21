# Optional verification for a future signed build. Does not sign or install anything.
param([Parameter(Mandatory)][ValidatePattern('^[0-9A-Fa-f]{40}$')][string]$PublisherThumbprint)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$app = Join-Path $root 'build/desktop/TAT-Calendar-Manager.exe'
$version = ([version](Get-Item -LiteralPath $app).VersionInfo.FileVersion).ToString(3)
$setup = Join-Path $root "dist/desktop/TAT-Calendar-Manager-Setup-$version.exe"
foreach ($path in $app,$setup) {
    $file = Get-Item -LiteralPath $path
    if ($file.VersionInfo.FileVersion.Trim() -ne "$version.0") { throw "Version mismatch: $path" }
    $signature = Get-AuthenticodeSignature -LiteralPath $path
    if ($signature.Status -ne 'Valid' -or $signature.SignatureType -ne 'Authenticode' -or
        !$signature.TimeStamperCertificate -or $signature.SignerCertificate.Thumbprint -ne $PublisherThumbprint) {
        throw "Expected a valid timestamped Authenticode signature from the approved publisher on $path"
    }
}
Write-Output "Verified signed app and setup for $version."
