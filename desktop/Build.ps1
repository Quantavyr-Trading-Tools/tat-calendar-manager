param(
    [switch]$SkipInstaller,
    [switch]$CommitCheck,
    [switch]$ReleaseArchive,
    [switch]$MeasureCoverage,
    [string]$IsccPath,
    [string]$BrowserModules
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$verify = !$SkipInstaller -or $CommitCheck -or $ReleaseArchive
if ($verify) {
    & "$repoRoot/scripts/CheckSource.ps1" -Archive:($CommitCheck -or $ReleaseArchive)
    if (!$BrowserModules) { $BrowserModules = "$repoRoot/build/site-tests/node_modules" }
    $previousPath = $env:NODE_PATH
    try {
        if (Test-Path -LiteralPath $BrowserModules) { $env:NODE_PATH = $BrowserModules }
        node "$repoRoot/scripts/CheckBrowser.cjs"
        if ($LASTEXITCODE) { throw 'Site tests failed. See docs/CHECKS.md.' }
    } finally { $env:NODE_PATH = $previousPath }
}
$buildDir = Join-Path $repoRoot 'build/desktop'
$distDir = Join-Path $repoRoot 'dist/desktop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$framework = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$wpf = Join-Path $framework 'WPF'
$assemblyInfo = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'AssemblyInfo.cs') -Raw
if ($assemblyInfo -notmatch '\[assembly: AssemblyFileVersion\("(?<version>\d+\.\d+\.\d+)\.0"\)\]') { throw 'Cannot read desktop version from AssemblyInfo.cs.' }
$version = $Matches.version
if (-not $assemblyInfo.Contains("[assembly: AssemblyVersion(`"$version.0`")]")) {
    throw "AssemblyVersion and AssemblyFileVersion must both be $version.0."
}
$mainXaml = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Main.xaml') -Raw -Encoding UTF8
if (-not $mainXaml.Contains("Text=`"VERSION $version`"")) {
    throw "The displayed version in Main.xaml must be $version."
}
& (Join-Path $PSScriptRoot 'tests/CheckCatalog.ps1')

if (-not (Test-Path -LiteralPath $compiler)) { throw "C# compiler missing: $compiler" }
$frameworkRelease = (Get-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full' -ErrorAction SilentlyContinue).Release
if (-not $frameworkRelease -or $frameworkRelease -lt 528040) { throw '.NET Framework 4.8 or later is required.' }
if (-not (Test-Path -LiteralPath (Join-Path $env:WINDIR 'System32/winsqlite3.dll'))) { throw 'Windows winsqlite3.dll is missing.' }
New-Item -ItemType Directory -Force -Path $buildDir | Out-Null
$iconPath = Join-Path $buildDir 'Calendar.ico'
$iconScript = Join-Path $PSScriptRoot 'Icon.ps1'
if (-not (Test-Path -LiteralPath $iconScript)) { throw "Icon script missing: $iconScript" }
& $iconScript -OutputPath $iconPath
if (-not (Test-Path -LiteralPath $iconPath)) { throw 'Icon generation failed.' }

$sources = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File | Sort-Object Name | ForEach-Object { $_.FullName })
if ($sources.Count -eq 0) { throw 'No C# source files found.' }
$app = Join-Path $buildDir 'TAT-Calendar-Manager.exe'
$references = @(
    (Join-Path $wpf 'PresentationCore.dll'),
    (Join-Path $wpf 'PresentationFramework.dll'),
    (Join-Path $wpf 'WindowsBase.dll'),
    (Join-Path $framework 'System.Runtime.Serialization.dll'),
    (Join-Path $framework 'System.Xaml.dll')
)
$common = @('/nologo','/warnaserror+','/platform:x64','/codepage:65001',"/win32icon:$iconPath",
    "/resource:$repoRoot/LICENSE,LICENSE",
    "/resource:$PSScriptRoot/Main.xaml,Main.xaml", "/resource:$PSScriptRoot/termine.txt,termine.txt")
foreach ($reference in $references) { $common += "/reference:$reference" }
& $compiler $common /target:winexe /optimize+ /main:TatCalendar.Program "/out:$app" $sources
if ($LASTEXITCODE -ne 0) { throw "App compilation failed (Exitcode $LASTEXITCODE)." }

if ($MeasureCoverage) {
    . (Join-Path $repoRoot 'scripts/Coverage.ps1')
    $sources = @(New-CoverageSources $sources $buildDir)
}
$testSources = @($sources) + @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'tests') -Filter '*.cs' -File -ErrorAction SilentlyContinue | Sort-Object Name | ForEach-Object { $_.FullName })
if ($testSources.Count -le $sources.Count) { throw 'No desktop tests found.' }
$testExe = Join-Path $buildDir 'TAT-Calendar-Manager.Tests.exe'
& $compiler $common /target:exe /define:CHECK_UI /main:TatCalendar.Tests "/out:$testExe" $testSources
if ($LASTEXITCODE -ne 0) { throw "Test compilation failed (Exitcode $LASTEXITCODE)." }
if ($MeasureCoverage) {
    $run = Start-Process -FilePath $testExe -PassThru -Wait -WindowStyle Hidden -RedirectStandardOutput (Join-Path $buildDir 'test-output.txt') -RedirectStandardError (Join-Path $buildDir 'test-errors.txt')
    Get-Content (Join-Path $buildDir 'test-output.txt')
    if ($run.ExitCode) { throw (Get-Content (Join-Path $buildDir 'test-errors.txt') -Raw) }
    Write-CoverageResult $buildDir $run.Id
} else {
    & $testExe
    if ($LASTEXITCODE -ne 0) { throw "Desktop tests failed (Exitcode $LASTEXITCODE)." }
}

if ($verify) {
    & "$repoRoot/scripts/CheckRelease.ps1" -ReferencesOnly:($env:GITHUB_ACTIONS -eq 'true')
    & "$repoRoot/scripts/New-Sbom.ps1"
}
if ($SkipInstaller) {
    Write-Host "App and test build completed: $buildDir"
    return
}
$iscc = $IsccPath
if ($iscc -and -not (Test-Path -LiteralPath $iscc -PathType Leaf)) { throw "ISCC.exe not found: $iscc" }
if (-not $iscc) {
    $isccCandidates = @(
        (Join-Path $env:LOCALAPPDATA 'Programs/Inno Setup 6/ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 6/ISCC.exe'),
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6/ISCC.exe')
    )
    $iscc = $isccCandidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
}
if (-not $iscc) { throw 'Inno Setup 6 ISCC.exe not found. Use -SkipInstaller to build the app and tests only.' }
New-Item -ItemType Directory -Force -Path $distDir | Out-Null
& $iscc /Q "/DAppExe=$app" "/DAppIcon=$iconPath" "/DOutputDir=$distDir" "/DAppVersion=$version" (Join-Path $PSScriptRoot 'Setup.iss')
if ($LASTEXITCODE -ne 0) { throw "Installer build failed (Exitcode $LASTEXITCODE)." }
$installer = Join-Path $distDir "TAT-Calendar-Manager-Setup-$version.exe"
if ((Get-Item -LiteralPath $installer).VersionInfo.FileVersion.Trim() -ne "$version.0") {
    throw "Installer file version must be $version.0."
}
$hash = Get-FileHash -LiteralPath $installer -Algorithm SHA256
Set-Content -LiteralPath ($installer + '.sha256') -Value ("{0}  {1}" -f $hash.Hash.ToLowerInvariant(), [IO.Path]::GetFileName($installer)) -Encoding ASCII
Write-Host "Installer created: $installer"
