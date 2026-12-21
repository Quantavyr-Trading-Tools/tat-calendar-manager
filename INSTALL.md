# Install TAT Calendar Manager on Windows

Free beta 0.3.12 · Windows 10 or 11, 64-bit (x64) · English

**Already have Trade Automation Toolbox on your PC?** Start with the [browser demo](https://quantavyr-trading-tools.github.io/tat-calendar-manager/#demo). You do not need to close TAT, install anything or connect an account. The demo shows example screens. It cannot change your trades.

**Only install this beta for practice.** Use a separate Windows account without TAT or real trading data. TEST inside Calendar Manager is a choice of database, not a way to isolate your computer. If you are unsure about your setup, use the demo instead.

> **Use at your own risk.** Saving to TEST or LIVE writes directly to the selected TAT database. Incorrect dates can affect trading and cause financial loss. Try the demo first, then practice offline with sample data. Before any database write, verify your backup and review every affected schedule. Never rely on a saved date alone to prevent a trade. This beta comes without warranty. [MIT license and liability terms](LICENSE)

## Get the beta

1. Download the [Windows installer](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/releases/download/v0.3.12/TAT-Calendar-Manager-Setup-0.3.12.exe). Its name is `TAT-Calendar-Manager-Setup-0.3.12.exe`. Leave it in Downloads for now.
2. Download its [small verification file](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/releases/download/v0.3.12/TAT-Calendar-Manager-Setup-0.3.12.exe.sha256). Its name ends in `.exe.sha256`. If your browser opens it as text, save it with its original name.
3. [Check both files](#verify-the-installer) before opening the installer. You do not need the source ZIP or any programming tools.

## Verify the installer

Open [Check my download](https://quantavyr-trading-tools.github.io/tat-calendar-manager/#verify) in your browser. Select the installer first and the small verification file second. The check runs on your PC. Neither file is uploaded.

- **Files match** means the installer matches the supplied checksum. Only continue if you obtained both files from the [Quantavyr beta release](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/releases/tag/v0.3.12) and trust the source.
- **If the check fails**, leave the installer closed. Check that you selected both files for the same version. If Downloads contains a renamed copy such as `Setup (1).exe` or a checksum ending in `.sha256.txt`, download both files into an empty folder and keep the original filenames. Stop if anything is missing or different.
- **Windows may say the publisher is unknown.** This beta has no digital signature. Matching files cannot confirm who made them. If Windows blocks the installer or you are unsure, stop and use the demo. Keep Windows protections enabled.

## Install, update or uninstall

1. In the separate Windows account, open the verified **.exe** file. Keep the suggested folder. A desktop shortcut is optional.
2. Choose **Install**, then **Finish**. Open the Windows **Start** menu, type **TAT Calendar Manager** and open the app.
3. Leave **TEST** selected. Choose **Work offline** if prompted. **No TEST database found** is normal for this exercise. Do not select **Read from TAT** or **Save to TEST**.
4. [Try one date and undo it](README.md#quickstart). You can close the app afterwards.

![Upcoming Events with TEST selected and no connected database](site/images/events.png)

### If something goes wrong

| What you see | What to do |
| --- | --- |
| Setup says a Windows component is missing | It needs .NET Framework 4.8 or later and Windows SQLite. Ask for help with Windows updates. Do not download individual DLL files. |
| You see a real TAT location or schedule | Stop the exercise. Decline access and use the browser demo. |
| You accidentally saved changes or are unsure | Do not save again. Follow the [recovery instructions](SECURITY.md#if-something-goes-wrong). |

Need help? [Send a message without a GitHub account](https://quantavyr-trading-tools.github.io/tat-calendar-manager/#contact). For public GitHub support, [ask a question](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/issues/new?template=question.yml) or [report an installation problem](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/issues/new?template=bug.yml). Posts are public. Keep personal information, screenshots and files out of them.

**Update** — Close Calendar Manager, check the new installer and run it under the same Windows account. Back up your draft first. Version 0.3.12 can read earlier drafts, but older versions cannot open the new strategy format.

**Uninstall** — In Windows **Settings → Apps**, find **TAT Calendar Manager** and choose **Uninstall**. Local drafts, preferences and backups remain. Uninstalling does not remove previously saved blackout dates from TAT.

## Startup checks

**Work offline** skips reading TAT. It does not turn off internet requests. To avoid any requests on the first launch, disconnect the practice computer from the internet before opening the app. In **Refresh Calendar**, clear **Refresh automatically at startup** and choose **Save settings**. In **About & Sources**, clear **Check GitHub for updates at startup**. Close the app before reconnecting.

New installations check Economy Facts for dates and GitHub for updates by default. If you upgraded from 0.3.10, turn off the GitHub check again to keep it off. [Privacy and network requests](docs/PRIVACY.md)

## Technical details

<details>
<summary>Optional PowerShell verification and developer downloads</summary>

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


[Source ZIP](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/releases/download/v0.3.12/TAT-Calendar-Manager-Source-0.3.12.zip) · [ZIP checksum](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/releases/download/v0.3.12/TAT-Calendar-Manager-Source-0.3.12.zip.sha256) · [Dependency inventory](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/releases/download/v0.3.12/TAT-Calendar-Manager-0.3.12.cdx.json) · [Inventory checksum](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/releases/download/v0.3.12/TAT-Calendar-Manager-0.3.12.cdx.json.sha256)

GitHub also generates source archives. Their checksums differ from the named release package.

</details>

## Build from source

Extract the verified ZIP to a short local path such as `C:\src`. Deep folder nesting can make SQLite fail to open a temporary test backup with error 14. If that happens, use a shorter path and repeat the checks.

If you downloaded a release ZIP, follow the `INSTALL.md` included in that archive. The checks below apply to the current main branch. Review the code and scripts before running them. Open PowerShell 7 with Roslyn at the repository root. Prepare Inno Setup 6 and the [Edge test dependencies](docs/CHECKS.md) for the full check. Install Node.js with npm for the security check. It sends browser test dependency names and versions to the public npm registry and stops if the audit fails or reports high or critical vulnerabilities. The build uses the x64 C# compiler at `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`, WPF and `docs\source-review.json`.

```powershell
.\scripts\check.ps1
```

This command verifies the calendar digests, builds the app, runs synthetic tests and rebuilds the installer. It checks the setup version and SHA-256 without installing the app. For app tests alone, run `.\desktop\Build.ps1 -SkipInstaller`. After a successful run, use `build\desktop\TAT-Calendar-Manager.exe` and follow the [quickstart](README.md#quickstart).

### Build a setup package

Prepare the [Edge test dependencies](docs/CHECKS.md) before building an installer. The Git hook is only needed in a Git clone.

Install [Inno Setup 6](https://jrsoftware.org/isdl.php) from its publisher. The build has been tested with Inno Setup 6.7.1. From the repository root, run the following command.

```powershell
.\desktop\Build.ps1
```

If `ISCC.exe` is outside its usual installation folders, pass its actual path using `-IsccPath`. The app and tests build first. The unsigned installer and its checksum go to `dist\desktop`. Rebuilding may change the hash. If a build or test fails, stop and investigate before running any output.
