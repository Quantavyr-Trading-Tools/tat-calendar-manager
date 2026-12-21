# TAT Calendar Manager

[Quantavyr Trading Tools](https://github.com/Quantavyr-Trading-Tools) · Free Windows app · Beta 0.3.12

**Plan which days your Trade Automation Toolbox (TAT) schedules should skip.** Choose holidays, Fed meetings or economic announcements once. For example, you can skip inflation report days for one options strategy while the others follow your usual rules.

**Already have TAT on this PC?** [Try the interactive demo](https://quantavyr-trading-tools.github.io/tat-calendar-manager/#demo) first. Toggle a Fed rule for both strategies, then skip the CPI report for just one. A four-step walkthrough shows the Windows app. You can leave TAT open. Nothing is installed, read from TAT or saved to it.

[Download for Windows](https://quantavyr-trading-tools.github.io/tat-calendar-manager/#install) · [Installation guide](INSTALL.md) · [Get help](#help-and-development) · [What's new in 0.3.12](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/releases/tag/v0.3.12)

> **Before installing** — This unsigned beta is for practice in a separate Windows account without TAT or real trading data. If you only have one Windows account and use it for TAT, stick to the browser demo.

> **Use at your own risk.** Saving to TEST or LIVE writes directly to the selected TAT database. Incorrect dates can affect trading and cause financial loss. Try the demo first, then practice offline with sample data. Before any database write, verify your backup and review every affected schedule. Never rely on a saved date alone to prevent a trade. This beta comes without warranty. [MIT license and liability terms](LICENSE)

![Calendar Manager showing upcoming events, dates and the days marked No Trade](site/images/events.png)

## Quickstart

**Try one day and undo it.** After [installation](INSTALL.md), open **TAT Calendar Manager** from the Windows Start menu in your practice account.

1. Leave **TEST** selected. Choose **Work offline** if asked. **No TEST database found** is expected here.
2. Open **Calendar**. Keep the 90-day **Save period**. Pick a future day with no event and choose **Change to No Trade**.
3. Choose **View dates**. Find the day in **Local Calendar Preview**. It is in your local plan only.
4. Close the preview, open the same day and choose **Reset Override**. Check **View dates** again. The day should be gone.

[See the calendar](site/images/calendar.png) · [See the preview](site/images/plan.png) · [Set exceptions for one strategy](HOWTO.md#set-exceptions-for-a-strategy)

## What happens to my TAT schedules?

| Question | Answer |
| --- | --- |
| Will it connect automatically? | The app looks for a local TAT database and asks before reading it. For practice, choose **Work offline**. |
| Is TEST just a preview? | **No.** After a connection, **Save to TEST** can change real TEST schedules immediately. Use **View dates** for the local preview. Leave LIVE disconnected. |
| Does changing a rule change TAT? | Edits stay in your local draft. A separate save can change future blackout dates on active schedules. Plans with strategies and LIVE saves require review and confirmation. |
| What about existing dates and open trades? | Manual dates stay in place. The app only removes dates it can verify it added. It does not place orders, change open positions or edit daily tasks. |
| Must I leave the app open? | No. Your draft stays on your PC. Closing the app does not undo dates already saved to TAT. |
| When does TAT use saved dates? | The timing is unverified. A restart or nightly reset may be needed. A successful save does not guarantee TAT will skip a trade. |

[How dates reach TAT](HOWTO.md#how-blackout-dates-reach-tat) · [User guide](HOWTO.md) · [Common questions](docs/FAQ.md) · [Safety and recovery](SECURITY.md)

## Calendar data

**Work offline** skips reading TAT. By default the app still checks GitHub for updates and Economy Facts for calendar dates at startup. [Turn off these checks](INSTALL.md#startup-checks). Updates are installed manually.

Open [About & Sources](site/images/about.png) for the application version, links to providers, last successful checks and coverage. The offline calendar covers December 2026 through December 2027. Check later dates manually when a warning appears.

The app filters the Bureau of Labor Statistics release calendar via [Economy Facts](https://economyfacts.us/calendar/sources) under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) and converts CPI and Employment Situation releases to New York dates. Federal Reserve meetings and Cboe regular trading hours are separate optional downloads. [Refresh guide](HOWTO.md#refresh-calendar) · [Source notices and coverage](docs/SOURCES.md)

[Monthly calendar](site/images/calendar.png) · [Trading rules](site/images/rules.png) · [Offline plan](site/images/plan.png) · [Synthetic schedule review](site/images/review.png)

## Help and development

[Send a message without a GitHub account](https://quantavyr-trading-tools.github.io/tat-calendar-manager/#contact). Choose a question, suggestion, problem or calendar correction. Formspree forwards the message by email. Include your email only if you want a reply. [How feedback is handled](docs/PRIVACY.md#project-site-and-support)

**Prefer GitHub?**

[Ask a question](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/issues/new?template=question.yml) · [Suggest a feature](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/issues/new?template=feature.yml) · [Report a problem](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/issues/new?template=bug.yml) · [Correct a date](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/issues/new?template=calendar.md)

Use your GitHub account to post in English or German. Treat posts as public. Use made-up examples only. Never share real data, account details, screenshots, files or logs. For unexpected changes to trading data or security issues, [report privately](SECURITY.md#report-a-vulnerability).

[Browse answers](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/issues) · [Installation help](INSTALL.md) · [Privacy](docs/PRIVACY.md)

<details>
<summary>For developers · source and build instructions</summary>

[Source ZIP](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/releases/download/v0.3.12/TAT-Calendar-Manager-Source-0.3.12.zip) · [Build from source](INSTALL.md#build-from-source) · [Windows tests](desktop/README.md)


[Developer guide](docs/DEVELOPMENT.md) · [Architecture](docs/ARCHITECTURE.md) · [Roadmap](docs/ROADMAP.md) · [Windows changelog](CHANGELOG.md) · [Code of conduct](CODE_OF_CONDUCT.md)

</details>

The [MIT License](LICENSE) covers the project’s own code and documentation. Calendar providers and Trade Automation Toolbox have [separate terms](docs/SOURCES.md).

TAT Calendar Manager is an independent project unaffiliated with Trade Automation Toolbox.
