# Safety and security

## Evaluation and write boundaries

Release testing for 0.3.12 uses synthetic SQLite databases. Use **TEST** in a clean Windows profile without TAT. Choose **Work offline** if prompted. TEST can refer to an actual database, so leave real TEST and LIVE data disconnected during evaluation.

See [privacy and network requests](docs/PRIVACY.md) for local storage, website hosting and third-party connections. Calendar downloads use HTTPS. With no saved settings the app checks GitHub for updates and requests the [Economy Facts release calendar](https://economyfacts.us/releases/calendar.json) at startup. Disable GitHub checks in **About & Sources**. **Refresh Calendar** lets you disable calendar checks or select other [providers](docs/SOURCES.md). Saved calendar preferences and saved GitHub opt-outs carry over on upgrade. Providers receive normal connection information such as your IP address and the application version. Requests contain no TAT paths, schedules, drafts or credentials. The per-user `%LOCALAPPDATA%\TAT Calendar Manager\Calendar` directory holds source settings and validated public dates, shared across TEST and LIVE. Avoid distributing these files. Local checksums detect damage and provide no proof of authorship.

TEST and LIVE have separate drafts, ownership records and backups. The fixtures have no independent in-database TEST or LIVE identifier. Verify the target path before approving a read. If the app detects a unique local database, it asks before reading schedules. An approved read may let SQLite manage sidecar files. **TAT location** displays the detected path and last read status without opening the database. Reloading requires fresh permission and keeps the local draft.

**Save to TEST** starts a direct write for all active trade schedules when a valid plan has changes, the TEST target and ownership are verified, and there are no source warnings, catalog gaps or legacy scope restrictions. Saves through **Review dates**, an exit or instance-change prompt, LIVE or an eligible plan with warnings or legacy restrictions require review, schedule acknowledgment, **Allow Write Access** and typed confirmation of the exact instance. Every write requires a verified full backup and changes only future dates in `ScheduleMaster.TradeBlackoutDates` for active trade schedules within the confirmed period starting tomorrow in New York. An active schedule with `TradeExactDates` configured or blackout dates that cannot be parsed safely as comma-separated ISO dates blocks the save. It removes only dates it can verify it owns and preserves manual blackout dates, daily tasks, other fields, positions and orders. Edits and time passing never trigger a database write automatically.

Use a single blackout-date writer per database. Stop if file identity, scope or date ownership is ambiguous, if another writer may be active or if the comparison is stale. An external writer removing and restoring an identical date between reads can escape detection. We have not verified trade suppression or LIVE behavior. Any real use requires a separate decision for each instance.

If a separate pilot is approved, verify future dates in TAT after a TAT restart or the next computer-local midnight reset. When TAT will use an external change remains unverified. [TAT scheduling and reset](docs/SOURCES.md#tat-scheduling)

## If something goes wrong

1. Stop further saves and preserve the current files. A write may have committed even if verification or reload fails. Avoid retrying or replacing any file while the outcome is uncertain.
2. Keep drafts, ownership records, pending state and backups together and separated by instance. Drafts are under `%LOCALAPPDATA%\TAT Calendar Manager\Drafts`. The `TEST` and `LIVE` folders under the same parent hold ownership records, pending state and backups.
3. Protect backups with the Windows account and storage controls. They may contain sensitive data. The app provides neither automatic full restore nor automatic backup expiration or additional encryption.
4. If the outcome is unclear, obtain a private review before taking recovery action. Never copy a backup over a database in use. Uninstalling leaves applied blackout dates and local records in place.

## Installer integrity

The setup and app are unsigned. Follow the [verification instructions](INSTALL.md#verify-the-installer). If you suspect tampering, stop before running the file and record its name, version and observed SHA-256 digest for private review.

## Report a vulnerability

Use [GitHub private vulnerability reporting](https://github.com/Quantavyr-Trading-Tools/tat-calendar-manager/security/advisories/new) for possible unauthorized writes, loss of dates, data exposure or installer tampering. If the form is unavailable, wait for a private channel. Never post vulnerability details in public issues or pull requests.

Include the app version, Windows version, expected behavior, observed impact and a minimal synthetic example. Keep real databases, backups, logs, screenshots, personal paths, account details and ownership records private.
