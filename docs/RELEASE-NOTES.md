# TAT Calendar Manager 0.3.12 · Windows x64 beta

**New here?** [Try the browser demo](https://quantavyr-trading-tools.github.io/tat-calendar-manager/#demo) without installing anything. For Windows, download the file ending in `.exe` and its matching `.exe.sha256` file. [Check the files and install](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/blob/v0.3.12/INSTALL.md).

Plan blackout dates for Trade Automation Toolbox using a local calendar. Review market holidays, early closes, Fed meetings, US jobs and CPI dates. Set rules by category or override a single day.

**Evaluate with synthetic data in a clean Windows profile without TAT.** Choose **Work offline** to skip reading schedules. The built-in calendar covers December 2026 through December 2027. Compatibility with real TAT databases and the effect on future scheduling remain unverified.

## What’s in this beta

- Version 0.3.12 adds strategy-specific rules and individual dates. Schedules inherit global settings until you override them. Plans with strategies require review and instance confirmation.

- Recheck ownership records before committing and keep instance-specific drafts separate. The optional CycloneDX inventory describes the application dependencies.

- **Save to TEST** can immediately update eligible TEST schedules without strategies, including removal of app-owned dates, without another confirmation. Choose **Review dates** first for a detailed preview. LIVE, source warnings, insufficient coverage and legacy scope restrictions retain review and confirmation for eligible saves.
- A separate result dialog reports verified changes, no changes or errors. If a write is unconfirmed, stop and follow the recovery guide before trying again.
- GitHub update checks are on by default and include published prereleases with numeric tags. The app checks the first 30 releases for a newer vX.Y.Z. Download and installation remain manual. To opt out, clear **Check GitHub for updates at startup** in **About & Sources**, including after an upgrade from 0.3.10.

**Network access.** New profiles also check Economy Facts at startup. Fed and Cboe downloads are optional. **Work offline** skips the TAT read only. For a first run without requests, disconnect before opening the app, disable GitHub checks under **About & Sources** and automatic calendar refresh under **Refresh Calendar**, save settings and close the app before reconnecting.

**Upgrading from an earlier build?** Back up your local draft before using strategy exceptions. Older versions cannot open the new strategy draft format. See the [user guide](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/blob/v0.3.12/HOWTO.md#set-exceptions-for-a-strategy).

## Install or build

Windows 10 or later, x64, .NET Framework 4.8 or later and Windows SQLite are required. The installer and app are unsigned. Keep Windows protections enabled. Verify the setup or named source ZIP against its companion SHA-256 file from a trusted source. Extract the ZIP to a short path, review the scripts and run `.\scripts\check.ps1` from the extracted project root.

[Installation](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/blob/v0.3.12/INSTALL.md) · [Quickstart](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/blob/v0.3.12/README.md#quickstart) · [Safety and recovery](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/blob/v0.3.12/SECURITY.md) · [Privacy](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/blob/v0.3.12/docs/PRIVACY.md)

Independent project unaffiliated with Trade Automation Toolbox. The MIT license applies to the project's own code and documentation. The ZIP checksum applies only to the named source package.
