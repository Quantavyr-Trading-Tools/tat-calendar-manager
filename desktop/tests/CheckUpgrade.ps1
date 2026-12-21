# Check an earlier version against 0.3.12 under a new, shared test-only Inno identity.
# Never run an installer with the user's AppId and never start the application.
# File preservation checks cover only neighboring files under the synthetic profile.
param(
    [Parameter(Mandatory = $true)][string]$IsccPath,
    [Parameter(Mandatory = $true)][string]$BaselineDirectory
)
$ErrorActionPreference = 'Stop'
$root = (Get-Item -LiteralPath $PSScriptRoot).Parent.Parent.FullName
$installId = [guid]::NewGuid().ToString()
$test = Join-Path $root "build\upgrade-$installId"
$fixtureProfile = Join-Path $test 'Profile'
$install = Join-Path $fixtureProfile 'Programs\Calendar'
$old = (Resolve-Path -LiteralPath $BaselineDirectory).Path
$new = Join-Path $root 'build\desktop'
$source = Join-Path $root 'desktop'
$releaseVersion = '0.3.12'
$release = Join-Path $root "dist\desktop\TAT-Calendar-Manager-Setup-$releaseVersion.exe"
$expected = (Get-Content -LiteralPath ($release + '.sha256') -Raw).Trim()
if ("$((Get-FileHash -LiteralPath $release).Hash)  $([IO.Path]::GetFileName($release))" -ne $expected) { throw 'Checksum mismatch.' }
if ((Get-Item -LiteralPath $release).VersionInfo.FileVersion.Trim() -ne "$releaseVersion.0") { throw 'Wrong release installer version.' }
$icon = Join-Path $new 'Calendar.ico'
$binary = 'TAT-Calendar-Manager.exe'
$uninstall = Join-Path $install 'unins000.exe'
$releaseId = 'AppId={{B094EFA7-E15C-48A6-8985-C343B752CF07}'
$testId = 'AppId={{' + $installId + '}'
$registration = "HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{$installId}_is1"
$defaultDir = 'DefaultDirName={localappdata}\Programs\TAT Calendar Manager'
$appFile = 'Source: "{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion'
$quiet = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/NOCLOSEAPPLICATIONS')
if (Test-Path -LiteralPath $registration) { throw 'Test identity is already registered.' }
New-Item -ItemType Directory -Path $test | Out-Null

function New-UpgradeFixture([string]$Version, [string]$ScriptDir, [string]$PayloadDir) {
    $payload = Join-Path $PayloadDir $binary
    if ((Get-Item -LiteralPath $payload).VersionInfo.FileVersion -ne "$Version.0") { throw "Wrong payload for $Version" }
    $script = Get-Content -LiteralPath (Join-Path $ScriptDir 'Setup.iss') -Raw -Encoding UTF8
    $sections = @{}
    foreach ($section in [regex]::Matches($script, '(?m)^\[(?<name>[^\]\r\n]+)\][ \t]*\r?$[\s\S]*?(?=^\[|\z)')) {
        $name = $section.Groups['name'].Value
        if ($sections.ContainsKey($name) -or $name -cnotin @('Setup', 'Languages', 'Tasks', 'Files', 'Icons', 'Code')) {
            throw "Unexpected installer section ($name)."
        }
        $sections[$name] = ($section.Value -split '\r?\n', 2)[1].Trim()
    }

    $setup = @{}
    $allowed = @(
        'AppId', 'AppName', 'AppVersion', 'AppPublisher', 'DefaultDirName', 'DefaultGroupName',
        'PrivilegesRequired', 'OutputDir', 'OutputBaseFilename', 'SetupIconFile', 'UninstallDisplayIcon',
        'ArchitecturesInstallIn64BitMode', 'ArchitecturesAllowed', 'MinVersion', 'VersionInfoVersion',
        'WizardStyle', 'Compression', 'SolidCompression', 'DisableProgramGroupPage',
        'AllowNoIcons', 'Uninstallable', 'CloseApplications', 'RestartApplications'
    )
    foreach ($line in ($sections.Setup -split '\r?\n')) {
        if ($line -match '^\s*(;|$)') { continue }
        if ($line -notmatch '^(?<key>[A-Za-z][A-Za-z0-9]*)=(?<value>.*)$' -or $Matches.key -cnotin $allowed -or
            $setup.ContainsKey($Matches.key)) {
            throw "Unexpected setup directive ($line)."
        }
        $setup[$Matches.key] = $Matches.value
    }
    $outputName = if ($Version -eq '0.3.3') { 'TAT-Calendar-Manager-Setup' } else { 'TAT-Calendar-Manager-Setup-{#AppVersion}' }
    if ("AppId=$($setup.AppId)" -cne $releaseId -or
        $setup.AppVersion -cnotin @($Version, '{#AppVersion}') -or
        "DefaultDirName=$($setup.DefaultDirName)" -cne $defaultDir -or
        $setup.PrivilegesRequired -cne 'lowest' -or
        $setup.OutputDir -cne '{#OutputDir}' -or
        $setup.OutputBaseFilename -cne $outputName -or
        $setup.SetupIconFile -cne '{#AppIcon}' -or
        $setup.UninstallDisplayIcon -cne "{app}\$binary" -or
        $sections.Files -cne $appFile) {
        throw "Unexpected identity, destination or payload in the $Version installer template."
    }

    $setup.AppId = $testId.Substring('AppId='.Length)
    $setup.DefaultDirName = $install.Replace('{', '{{')
    $setup.CloseApplications = 'no'
    $setup.DefaultGroupName = "Calendar-$installId"
    $setup.AppName = "Calendar upgrade check $installId"
    # Emit only checked directives and the application file. The release installer
    # has its own check for the packaged setup and its prerequisites.
    $directives = $setup.GetEnumerator() | Sort-Object Key | ForEach-Object { "$($_.Key)=$($_.Value)" }
    $language = 'Name: "english"; MessagesFile: "compiler:Default.isl"'
    $script = (@('[Setup]') + $directives + @('', '[Languages]', $language, '', '[Files]', $appFile, '')) -join "`r`n"
    if ($script -match '(?i)\{localappdata\}' -or $script.Contains($releaseId)) {
        throw 'Unsafe test installer.'
    }
    $out = New-Item -ItemType Directory -Path (Join-Path $test $Version)
    $iss = Join-Path $out.FullName 'Fixture.iss'
    [IO.File]::WriteAllText($iss, $script, [Text.UTF8Encoding]::new($true))
    $compileArgs = @()
    if ($setup.AppVersion -eq '{#AppVersion}') { $compileArgs += "/DAppVersion=$Version" }
    & $IsccPath /Q "/DAppExe=$payload" "/DAppIcon=$icon" "/DOutputDir=$($out.FullName)" $compileArgs $iss
    if ($LASTEXITCODE) { throw "Cannot compile $Version fixture." }
}

function Invoke-UpgradeFixture([string]$Version, [string]$PayloadDir) {
    $setupName = if ($Version -eq '0.3.3') { 'TAT-Calendar-Manager-Setup.exe' } else { "TAT-Calendar-Manager-Setup-$Version.exe" }
    $setup = Join-Path $test "$Version\$setupName"
    $params = $quiet + @('/NOICONS', "/DIR=""$install""", "/LOG=""$test\$Version.log""")
    $job = Start-Process -FilePath $setup -ArgumentList $params -PassThru -Wait -WindowStyle Hidden
    if ($job.ExitCode) { throw "Isolated installation failed. See $test" }
    $entry = Get-ItemProperty -LiteralPath $registration
    if ($entry.DisplayVersion -cne $Version -or $entry.InstallLocation.TrimEnd('\') -ne $install) {
        throw "Unexpected isolated registration after installing $Version."
    }
    if ((Get-FileHash -LiteralPath (Join-Path $install $binary)).Hash -ne
        (Get-FileHash -LiteralPath (Join-Path $PayloadDir $binary)).Hash) { throw "Wrong binary after installing $Version" }
    if ((Get-ChildItem -LiteralPath $install -Filter 'unins*.exe').Count -ne 1) { throw 'Expected a single uninstaller.' }
    if (Get-ChildItem -LiteralPath $install -Force | Where-Object { $_.Name -notmatch '^(TAT-Calendar-Manager\.exe|unins000\.(exe|dat|msg))$' }) {
        throw 'Unexpected payload.'
    }
    Write-Output "Verified $Version and byte-identical application binary."
}

$baselineVersion = ([version](Get-Item -LiteralPath (Join-Path $old $binary)).VersionInfo.FileVersion).ToString(3)
if ($baselineVersion -notin @('0.3.3','0.3.5','0.3.6','0.3.9','0.3.10','0.3.11')) { throw 'Unsupported upgrade baseline.' }
New-UpgradeFixture $baselineVersion $old $old
New-UpgradeFixture $releaseVersion $source $new
$sentinels = @{}
try {
    Invoke-UpgradeFixture $baselineVersion $old
    foreach ($rel in @('TEST\ownership.txt','LIVE\ownership.txt','TEST\sample.db3.bak','Drafts\live.txt','Drafts\test.txt','Calendar\settings.txt','Calendar\Bls.txt')) {
        $path = Join-Path $fixtureProfile "TAT Calendar Manager\$rel"
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $path) | Out-Null
        Set-Content -LiteralPath $path -Value "Synthetic data $rel" -Encoding ASCII
        $sentinels[$path] = (Get-FileHash -LiteralPath $path).Hash
    }
    Invoke-UpgradeFixture $releaseVersion $new
} finally {
    if (Test-Path -LiteralPath $uninstall -PathType Leaf) {
        $job = Start-Process -FilePath $uninstall -ArgumentList ($quiet + "/LOG=""$test\uninstall.log""") -PassThru -Wait -WindowStyle Hidden
        if ($job.ExitCode) { throw "Isolated uninstall failed. See $test" }
    }
}
foreach ($file in $sentinels.Keys) {
    if ((Get-FileHash -LiteralPath $file).Hash -ne $sentinels[$file]) { throw 'A file in the synthetic profile changed.' }
}
if ((Test-Path -LiteralPath (Join-Path $install $binary)) -or
    (Test-Path -LiteralPath $registration)) {
    throw 'Isolated uninstall left application data registered.'
}
Write-Output "Verified isolated upgrade and removal. Neighboring files in the synthetic profile are unchanged. Logs in $test."
