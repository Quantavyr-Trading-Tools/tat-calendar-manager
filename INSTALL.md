# Install or build TAT Calendar Manager

Version 0.3.12 requires x64 Windows 10 or later with a desktop, .NET Framework 4.8 or later and the Windows component `winsqlite3.dll`. Use a clean Windows profile without TAT for synthetic evaluation. Both the app and setup are unsigned.

## Get the beta

Open the [0.3.12 beta release](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/releases/tag/v0.3.12) and compare the file with the SHA-256 in the release notes before use. Keep Windows protections enabled.

- [Windows x64 setup](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/releases/download/v0.3.12/TAT-Calendar-Manager-Setup-0.3.12.exe) · [SHA-256](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/releases/download/v0.3.12/TAT-Calendar-Manager-Setup-0.3.12.exe.sha256) · [Verification steps](#verify-the-installer)
- [Source ZIP](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/releases/download/v0.3.12/TAT-Calendar-Manager-Source-0.3.12.zip) · [SHA-256](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/releases/download/v0.3.12/TAT-Calendar-Manager-Source-0.3.12.zip.sha256)
- [CycloneDX inventory](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/releases/download/v0.3.12/TAT-Calendar-Manager-0.3.12.cdx.json) · [SHA-256](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/releases/download/v0.3.12/TAT-Calendar-Manager-0.3.12.cdx.json.sha256)

Use the named source package for verification. GitHub generates separate archives with different checksums.

## Build from source

Extract the verified ZIP to a short local path such as `C:\src`. Deep folder nesting can make SQLite fail to open a temporary test backup with error 14. If that happens, use a shorter path and repeat the checks.

Use the complete 0.3.12 source tree. Review the code and scripts before running them. Open Windows PowerShell or PowerShell 7 at the repository root. The build uses the x64 C# compiler at `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`, WPF and `docs\source-review.json`.

```powershell
.\scripts\check.ps1
```

This command runs `.\desktop\Build.ps1 -SkipInstaller`, which verifies the embedded calendar digests, builds the app and runs synthetic SQLite and WPF tests. You can also run the desktop build command directly. After a successful run, use `build\desktop\TAT-Calendar-Manager.exe` and follow the [quickstart](README.md#quickstart).

On first launch with no saved settings, the app checks Economy Facts for upcoming CPI and US jobs dates. **Refresh Calendar** controls calendar requests and upgrades preserve saved calendar preferences. GitHub app update checks are on by default. Clear **Check GitHub for updates at startup** in **About & Sources** to opt out. The app saves the choice for future launches. Version 0.3.10 did not store an unchecked setting, so clear the checkbox after upgrading if you had left checks off. [Privacy and network requests](docs/PRIVACY.md)

### Build a setup package

Install [Inno Setup 6](https://jrsoftware.org/isdl.php) from its publisher. The build has been tested with Inno Setup 6.7.1. From the repository root, run the following command.

```powershell
.\desktop\Build.ps1
```

If `ISCC.exe` is outside its usual installation folders, pass its actual path using `-IsccPath`. The app and tests build first. The unsigned installer and its checksum go to `dist\desktop`. Rebuilding may change the hash. If a build or test fails, stop and investigate before running any output.

## Verify the installer

Use this check for your own successful build or a setup obtained through a source you already trust. To verify the source package, set `$setup` to `'TAT-Calendar-Manager-Source-0.3.12.zip'` instead. Place the downloaded file and its companion checksum in the same folder and open PowerShell there.

```powershell
& {
    $setup = 'TAT-Calendar-Manager-Setup-0.3.12.exe'
    $expected = (Get-Content -LiteralPath "$setup.sha256" -Raw -ErrorAction Stop).Trim()
    $actual = (Get-FileHash -LiteralPath $setup -Algorithm SHA256 -ErrorAction Stop).Hash
    if ($expected -ine "$actual  $setup") { throw 'Checksum or filename mismatch. Stop.' }
    $actual
}
```

Compare all 64 characters with the expected SHA-256 from the trusted source, if supplied separately. A checksum verifies the bytes against a reference digest. Publisher authentication requires separate proof. Stop if anything is missing or differs, the source is uncertain or Windows blocks execution. Keep Windows protections enabled.

## Install, update or uninstall

- **Install** by running the verified setup as the current Windows user. The default destination is `%LOCALAPPDATA%\Programs\TAT Calendar Manager`. Open the app from Start after setup finishes.
- **Update** after closing Calendar Manager. Download the replacement setup and its matching checksum manually, verify the setup and run it using the same Windows account. The installer preserves local drafts, ownership records, backups and calendar preferences. Drafts edited by 0.3.3 or later require 0.3.3 or later.
- **Uninstall** through Apps in Windows Settings. Drafts, backups and previously applied blackout dates remain on disk. Follow the [recovery guidance](SECURITY.md#if-something-goes-wrong) if a save outcome is uncertain.
