# Windows changelog

## 0.3.12 · Local Windows build

- Start every schedule with global rules. Assign schedules to local strategies in **Trading Rules** and override individual categories or dates.
- Review separate additions and managed removals per strategy, including opposite changes on the same day. Changed or missing assignments block saving until reviewed.
- Strategy drafts use format 3. Older builds cannot load them. Drafts without strategies stay in format 2.

## 0.3.11 · Windows x64 beta

- Recheck the writer and lock the prepared ownership record through the database commit. Reject drafts bound to the wrong instance.
- Save the app update preference atomically. Check malformed calendar caches before replacing them.
- Explore the local walkthrough, FAQ and developer guide. Release builds include a separate CycloneDX dependency inventory.

- **Check GitHub for updates at startup** is now on by default, including after upgrading from 0.3.10. Clear it in **About & Sources** to save an opt-out across launches.
- The startup check considers stable and beta releases among the first 30 public releases on GitHub. If a newer release has a version tag such as v0.3.11, the sidebar links to the highest available version. Download and installation are manual.

## 0.3.10 · Local Windows build

- Enable **Check GitHub for app updates at startup** in **About & Sources**. This optional check is off by default. A sidebar link opens the newer release in your browser. Installation stays manual.

## 0.3.9 · Local Windows build

- Show the save outcome in a dialog with **OK**, including verified writes, no changes since the last read and save failures.

## 0.3.8 · Local Windows build

- Offer direct **Save to TEST** for eligible changes across all active trade schedules. **Review dates**, exit, instance changes and LIVE still use the full confirmation flow. Source warnings, catalog gaps and legacy scope restrictions also require review and confirmation for eligible saves.

## 0.3.7 · Windows x64 beta

- Read the MIT license offline in **About & Sources**. The app and unsigned installer identify the publisher as mablass.
- Find the quickstart, source build instructions, checksum verification, privacy notice and security reporting links in the project documentation.
- Direct access to the selected local TAT database still requires confirmation. Cboe remains optional and existing provider choices carry over.

## 0.3.6 · December 18, 2026 · Windows preview

- Get official CPI and Employment Situation dates through Economy Facts. The app no longer requests the BLS calendar directly.
- Refresh Economy Facts at startup on a new profile. Keep saved startup preferences, provider selections and validated dates when updating.
- Open **About & Sources** for version information, provider links, refresh status, coverage and attribution.

## 0.3.5 · December 18, 2026 · Windows preview

- Calculate standard US options dates locally and offer a direct Cboe CSV refresh for regular sessions.
- Choose sources individually, including Fed meetings and the BLS release calendar. Startup downloads require opt-in. Show the last successful refresh per source and keep valid dates on failure.
- Recheck calendar files before saving to TAT. A changed or unreadable cache blocks the write. Calendar downloads leave TAT and local overrides untouched.

## 0.3.4 · December 18, 2026 · Windows preview

- Check the current period after each approved read, including at startup. Count each missing blackout date once, mark it **New** in the list and calendar and show partial coverage. Summarize removals separately. **Review dates** opens the same manual review as **Save to TAT**.
- Explain missing or inactive trade schedules in the main window and when saving. **Reload from TAT** asks for read permission again.
- Show the detected data folder, exact file and last read time under **TAT location**. Display the expected location when discovery is inconclusive.
- Keep dates from adjacent months selectable when they fall inside the save period. Label them with the abbreviated month, such as **Feb 1**. Gray out and disable only dates outside the period.
- Warn in the main views, review and confirmation when part or all of the save period is beyond the embedded calendar's December 31, 2027 end date.
- Stop the entire save if an affected date has a trade task or a task with an unclear type or start time. The running-task guard still applies independently.
- Include the release version in the installer and checksum filenames. Preserve the existing application identity.

## 0.3.3 · December 18, 2026 · Windows preview

- Remove schedule scope selection. Every save plan covers all active trade schedules, and any conflict blocks saving.
- Warn explicitly before saving an older limited-scope draft. Require explicit confirmation of all active schedules before writing.
- Keep **Save to TAT** visible when connected and explain when there are no updates or no active schedules.
- Keep **Reload from TAT** behind consent. Reload reads TAT and preserves the local draft.
- Share one **Save period** across the event list, calendar, rules preview, manual dates and database updates. Choose 30, 90 (default), 180 or 365 days starting tomorrow in New York. Existing later dates and their ownership stay intact.
- Save the period separately in each local draft. Earlier drafts start at 90 days. After the first edit, the new format requires 0.3.3 or later.
- Mark days outside the period in gray and disable them. Show **Closed** for the exchange session and **No Trade** for the local decision.
- Check the day again before committing and guard against a date change during Restore Defaults. Retry a briefly locked ownership file after verifying its contents, without repeating database writes.
- Retain verified backups. Remind users to check TAT after a restart or its next midnight reset. Today's tasks stay unchanged. Calendar Manager never restarts TAT.

## 0.3.2 · December 18, 2026 · Windows preview

- Ask before reading the selected TAT file at startup. Save edits automatically in separate local TEST and LIVE drafts.
- Show current TAT dates and require review plus typed instance confirmation to **Save to TAT**. When edits can be applied, offer to review them before exiting or changing instances. Users can also keep them local.
- Clarify empty-schedule guidance and use “schedules” for `ScheduleMaster` rows throughout current Windows documentation.
- Keep the existing installer AppId and upgrade from 0.3.1.

## 0.3.1 · December 18, 2026 · Windows preview

- Start in **Upcoming Events** with the next 90 days. Switch to a month, quarter or year. Change a day's trading status in one click and see the same override in the monthly calendar.
- Edit all seven default trading rules. Add manual blackout dates, reset individual overrides or confirm a return to the default rules. Each instance has its own persistent draft, even without TAT.
- Read active trade schedules across groups regardless of the group currently selected in TAT. Fresh or empty configurations no longer prompt for Alternate 1.
- Choose all active schedules, selected schedule groups or individual schedules. Review the exact inventory, additions, managed removals, manual dates, exclusions and conflicts before applying.
- Retain managed dates outside the selected scope. Preserve the 0.3.0 ownership format on read and migrate verified records during an approved update. Refuse stale drafts, changed inventories and ambiguous recovery states.
- Use an English interface, English setup and uninstaller, clearer confirmation steps and a neutral blue layout for Windows VPS screens. Setup keeps the 0.3.0 identity.
- Tested with synthetic databases. Compatibility with an actual TAT installation and daily scheduling remains unverified.

## 0.3.0 · December 18, 2026 · Windows preview

- Introduced a standalone WPF app with an embedded calendar, day exceptions and separate permissions for each instance.
- Added local discovery, three-stage consent, verified backups, transactions, post-write verification, interrupted-write recovery and a Windows x64 installer.
