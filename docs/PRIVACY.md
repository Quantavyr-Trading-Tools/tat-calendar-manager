# Privacy and network requests

## Windows app

The app looks for local TAT files in the selected TEST or LIVE location. You choose whether to read schedules. **Work offline** skips this read. Changing blackout dates requires a deliberate save. The **Save to TEST** button starts a write immediately when the plan qualifies. LIVE and other save paths use review and confirmation. [Write boundaries](../SECURITY.md#evaluation-and-write-boundaries) The app has no account, usage analytics or automatic crash reporting.

Drafts, settings, validated calendar dates, ownership records and database backups stay on your PC under `%LOCALAPPDATA%\TAT Calendar Manager`. A full backup can include sensitive information beyond the calendar. TEST and LIVE have separate drafts and database records. Drafts with strategies include local strategy names, exceptions, schedule IDs and fingerprints used to validate assignments. Calendar preferences and validated dates are shared. Uninstalling leaves local records and applied changes in place. Keep recovery files together and secure. [Recovery guidance](../SECURITY.md#if-something-goes-wrong)

## App updates

**About & Sources → Check GitHub for updates at startup** is on by default. Version 0.3.10 did not record an unchecked box. After upgrading, clear it once to keep checks off. Changes are saved immediately for the next launch. When enabled, the app requests the first 30 public releases from api.github.com once per launch. It considers stable and beta releases with version tags such as v0.3.12. GitHub receives your IP address and app version. No TAT data is sent. Calendar settings and **Work offline** do not control this request.

The sidebar links to the release on GitHub if a newer version is available. You choose whether to open the link, download the installer and run it.

## Calendar requests

A new profile requests CPI and US jobs dates from Economy Facts at startup. Federal Reserve and Cboe downloads are optional and off by default. Upgrades preserve saved preferences. Calendar requests are independent of TAT read permission.

Each enabled [provider](SOURCES.md) receives a direct HTTPS request for its public calendar, including the network IP address and the app version. The app sends no TAT files, paths, schedules, drafts or credentials. The app saves validated dates and update details locally. Links in **About & Sources** open in your browser when you click them.

In **Refresh Calendar**, clear **Refresh automatically at startup** and choose **Save settings** to stop future calendar requests at startup. **Refresh now** still contacts the selected sources. For a first run with no network requests, disconnect from the network before opening the app, disable both calendar refresh and GitHub checks and close the app before reconnecting.

## Project site and support

The static site uses local images and CSS. It does not load third-party tracking scripts. The download checker reads the two selected files locally. It never submits them. [GitHub Pages](https://docs.github.com/en/pages/getting-started-with-github-pages/what-is-github-pages) logs visitors’ IP addresses for security. GitHub also handles downloads, account activity and submitted reports under its [privacy statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement).

**Direct feedback.** Only pressing **Send message** submits the topic, app version, message and any optional name or reply email to [Formspree](https://formspree.io/legal/privacy-policy/). Formspree receives connection information such as your IP address, processes the submission and forwards it to the maintainer’s Gmail inbox. This does not create a public issue. Leave out personal trading details, credentials, files and logs. Without a reply email the maintainer cannot respond directly.

Maintainer [mablass](https://github.com/mablass) accepts [public issues](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/issues/new/choose) with synthetic data only. Keep real files, trading details and personal information out of reports. Follow the [private security reporting instructions](../SECURITY.md#report-a-vulnerability) for vulnerabilities.
