# TAT Calendar Manager

[Quantavyr Trading Tools](https://github.com/Quantavyr-Trading-Tools) · Windows x64 · Private beta 0.3.12

![TAT Calendar Manager for Windows](site/images/social.png)

[![Version 0.3.12 beta](site/images/badge-version.svg)](CHANGELOG.md) [![License MIT](site/images/badge-license.svg)](LICENSE) [![Platform Windows x64](site/images/badge-platform.svg)](INSTALL.md) [![Build Windows workflow](site/images/badge-build.svg)](.github/workflows/desktop.yml)

Plan blackout dates for Trade Automation Toolbox on Windows. The desktop app combines market holidays, Federal Reserve meetings and economic releases in one calendar. Set rules by event category, make exceptions for individual days and review the plan offline.

**New in 0.3.12** · Set global rules once, then [override a rule or a single day for one strategy](HOWTO.md#set-exceptions-for-a-strategy). For example, block CPI days for Iron Condor while other strategies follow the global calendar. Choose **Use global** to follow future rule changes again.

[Build from source](INSTALL.md#build-from-source) · [Strategy rules screenshot](site/images/strategy.png) · [Project page source](site/index.html)

To try the interactive demo, open `site/index.html` locally in a browser. This private beta has no published installer or GitHub Pages site.

The app reads the selected local TAT database with your permission. Review changes to future blackout dates across all active trade schedules before deciding whether to save. TEST and LIVE are separate.

**Beta safety.** Evaluate with synthetic data in a clean Windows profile without TAT. **Save to TEST** can update eligible TEST schedules in one click. Plans with strategies require review and instance confirmation. Use **Review dates** to inspect changes first. LIVE requires explicit confirmation. Compatibility with real TAT databases and the effect on future scheduling are unverified.

[Installation and self-build](INSTALL.md) · [User guide](HOWTO.md) · [FAQ](docs/FAQ.md) · [Safety and recovery](SECURITY.md)

![Upcoming Events in an offline TEST draft showing a shortened session and two market holidays](site/images/events.png)

## Quickstart

The update check cannot access private releases. At startup the app checks GitHub for newer stable and beta releases by default. When an update is available, the sidebar links to the release for manual installation. Clear **Check GitHub for updates at startup** in **About & Sources** to opt out. On a new profile, the app also checks Economy Facts at startup for US inflation and jobs dates. It also works without internet access. **Work offline** skips the TAT database read. To stop automatic calendar requests, open **Refresh Calendar**, clear **Refresh automatically at startup** and choose **Save settings**.

1. [Build the app](INSTALL.md). Open **TAT Calendar Manager** in the isolated profile. Leave **TEST** selected and choose **Work offline** if prompted.
2. Keep the 90-day **Save period**. In **Calendar**, select a day in the period with no event and choose **Change to No Trade**. The day shows **No Trade** and **Manual Override**.
3. Choose **View dates** to find that day in **Local Calendar Preview**. Close the preview, reopen the day and choose **Reset Override**. The day disappears from the blackout list.

Edits persist in the local draft. This exercise needs no TAT access.

## Calendar data

Open [About & Sources](site/images/about.png) for the application version, links to providers, last successful checks and coverage. The offline calendar covers December 2026 through December 2027. Check later dates manually when a warning appears.

The app filters the Bureau of Labor Statistics release calendar via [Economy Facts](https://economyfacts.us/calendar/sources) under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) and converts CPI and Employment Situation releases to New York dates. Federal Reserve meetings and Cboe regular trading hours are separate optional downloads. [Refresh guide](HOWTO.md#refresh-calendar) · [Source notices and coverage](docs/SOURCES.md)

[Monthly calendar](site/images/calendar.png) · [Trading rules](site/images/rules.png) · [Offline plan](site/images/plan.png) · [Synthetic schedule review](site/images/review.png)

## Development and support

[Developer guide](docs/DEVELOPMENT.md) · [Architecture](docs/ARCHITECTURE.md) · [Roadmap](docs/ROADMAP.md) · [Windows changelog](CHANGELOG.md) · [Code of conduct](CODE_OF_CONDUCT.md)

[Report a bug or calendar correction](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/issues/new/choose) using [synthetic examples](CONTRIBUTING.md). Use [private reporting](SECURITY.md#report-a-vulnerability) for security issues. [Privacy](docs/PRIVACY.md)

The [MIT License](LICENSE) covers the project’s own code and documentation. Calendar providers and Trade Automation Toolbox have [separate terms](docs/SOURCES.md).

TAT Calendar Manager is an independent project unaffiliated with Trade Automation Toolbox.
