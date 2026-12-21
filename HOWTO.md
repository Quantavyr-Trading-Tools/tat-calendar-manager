# Plan and review blackout dates

[Quickstart](README.md#quickstart) · [TEST and LIVE FAQ](docs/FAQ.md) · [Safety and recovery](SECURITY.md)

Already using TAT? [Explore the browser demo](https://quantavyr-trading-tools.github.io/tat-calendar-manager/#demo) without touching your schedules. For the installed beta, use a separate Windows account without TAT or trading data. Leave **TEST** selected and choose **Work offline** if asked.

Start with [one day you can undo](README.md#quickstart). The screenshots below use separate examples. You can skip calendar downloads during practice. The sections on connected schedules explain how the app works. Do not connect real TEST or LIVE data for this exercise.

## Refresh Calendar

When there are no saved settings, Economy Facts refreshes automatically at startup. The Federal Reserve and Cboe downloads start unchecked. Upgrades keep saved selections, including a previously enabled Cboe feed. The 0.3.5 BLS checkbox now controls Economy Facts. **Work offline** in the TAT prompt skips the database read. Calendar downloads have separate controls.

1. Select **Refresh Calendar** in the lower left. Choose **Economy Facts** for CPI and the monthly US jobs report. Select **Federal Reserve** for FOMC meetings or **Cboe** for US options if desired. Check [provider terms](docs/SOURCES.md) before enabling a source.
2. Select **Refresh now** to save the selection and download dates. To run these checks each time the app opens, select **Refresh automatically at startup**. **Save settings** alone makes no request.
3. Open **Refresh Calendar** again to see the last successful local time and coverage for each provider. **Check sources** means a download or local check failed. A failed request keeps the last valid dates or the offline calendar. Refresh any unreadable cache before saving to TAT.
4. Review the event list and any local overrides. A refresh never writes to TAT. To stop automatic calendar requests, clear the startup option and select **Save settings**. Previously validated dates stay on the PC.

![Source selection and startup setting](site/images/refresh.png)

## About & Sources

Select **About & Sources** above the version number. **Check GitHub for updates at startup** is on by default. Clear it to stop release checks on future launches. When a newer stable or beta release is found, the sidebar links to its GitHub page. Download and installation are manual. Each calendar source shows whether it updates at startup, runs manually or has downloads turned off. **Source** opens the provider’s page and **Feed** opens the file or page the app reads. Links open in your browser only when selected. Expand **App license** to read the MIT license offline. See [privacy and network requests](docs/PRIVACY.md) for what stays on the PC.

**Last success** is the local time of the last accepted download. **Built-in BLS dates** and **Calculated dates** describe offline data. **Earlier BLS cache** means the app still uses dates saved by an older version. A failed update keeps those dates available. Check important dates against the linked schedules, especially after a postponement.

![Application version, calendar providers, refresh status and license](site/images/about.png)

## Set the planning period

Choose a **Save period** of 30, 90, 180 or 365 days. The first day is tomorrow in New York and the last day shown is included. The same period applies to the event list, calendar, rule counts, manual date picker and save review. Filtering **Upcoming Events** to **Blackout dates** only changes what you see. Shortening the period keeps later overrides for when those days come back into range.

In the monthly calendar, dates from the adjacent months show a month abbreviation such as **Feb 1** and remain selectable when inside the save period. Only dates outside the save period are gray and disabled.

The bundled catalog covers December 2026 through December 31, 2027. If the period extends beyond coverage, the views and save dialogs warn you to check later dates manually. Once the whole period is past coverage, check every date manually. An empty day outside coverage gives no assurance about scheduled events. See [calendar sources](docs/SOURCES.md).

## Set a category rule

In **Trading Rules**, leave **Rules for** set to **Global rules**. Select the button under **Edit global rule**. Market Holiday and FOMC Rate Decision default to **No Trade**. The other five categories default to **Normal**. If several events share a date, one **No Trade** rule blocks the day unless it has an override. **Restore Defaults** resets all seven global rules and clears global overrides in the current period after confirmation. Strategy exceptions stay in place.

![Trading Rules lists default and local decisions for seven categories](site/images/rules.png)

## Set exceptions for a strategy

In the local 0.3.12 build you can skip setup entirely. New and unassigned schedules use global settings. TEST and LIVE keep separate strategies.

1. Open **Trading Rules → Manage strategies…**, enter a name and choose **Add strategy**. After a successful read, assign one or more active schedules to that name. Each schedule can have one strategy. Choose **Apply locally**.
2. Select the strategy under **Rules for**. Leave **Use global** wherever the rule should follow future global edits. Select **Normal** or **No Trade** to keep an explicit setting even when the global rule changes.
3. For a single date, click a day in **Calendar** or its status in **Upcoming Events**. Choose **Applies to** and set **This date only**. **Inherit** removes that date exception. **Add Blackout Date** also offers a scope.
4. Review the effective plan. A strategy date wins over a global date. Without a date override, each category uses its strategy rule or the global rule. Any effective **No Trade** category blocks the day. **Reset strategy** restores inheritance for every category and for dates in the current period. Assignments remain in place.

For example, set CPI to **No Trade** only for Iron Condor, assigned to two of three schedules. With a global setting of **Normal**, the overview shows **No Trade 2/3**. Set one CPI date to **Normal** for Iron Condor to skip only that occurrence. The next CPI date still follows the strategy rule.

Offline, **Varies** means local settings disagree. After a read, the overview counts active schedules. A strategy without assigned schedules affects none. If a link becomes outdated, review the schedule IDs in **Manage strategies…**, clear outdated links and assign the intended schedules again. Removing a local strategy returns its schedules to global rules. Existing manual TAT entries are preserved. A strategy draft needs version 0.3.12 or later.

## Make an exception and undo it

Without strategies, in **Calendar**, select a day and choose **Change to Normal** or **Change to No Trade**. Use **Add Blackout Date** to add an available date directly. Choose **Reset Override** in the day dialog or **Reset** in the event list to follow the rules again.

The **No Trade** label describes your plan. **Closed** describes the regular exchange session. A yellow **Manual Override** label identifies a date with its own setting.

Choose **View dates** to inspect the local plan. Look for **Plan saved locally** after an edit. If the draft cannot be saved, keep the app open and check available storage and the Windows profile.

![January 27 is set to Normal by a manual override and still has the FOMC event label](site/images/calendar.png)

## How blackout dates reach TAT

**Read and compare.** With your permission, **Read from TAT** and **Reload from TAT** open the selected SQLite database read-only. TEST uses `test.db3` and LIVE uses `data.db3`. Calendar Manager reads schedule groups, schedules and existing blackout dates. It compares each active trade schedule with your local plan and checks its own records to identify dates it previously added. Reloading keeps your edits. Editing rules, changing a day or refreshing the calendar only updates local data.

**Save changes.** Use **Review dates** to inspect the proposed changes first. **Save to TEST** can write immediately for an [eligible plan](SECURITY.md#evaluation-and-write-boundaries). LIVE and plans with strategies always require review and confirmation. Keep one writer per database. Before updating, Calendar Manager rechecks the schedules and daily tasks and verifies a full backup. Conflicting tasks, changed schedules, unclear ownership, exact trade dates or unreadable date lists block the save.

The only field updated is `ScheduleMaster.TradeBlackoutDates`, a comma-separated list of dates in `YYYY-MM-DD` format. Changes apply per active trade schedule from tomorrow in New York through the last day of the save period.

- **No Trade** adds a missing date. An existing manual entry stays manual.
- **Normal** removes a date only if Calendar Manager can prove it added that date to that schedule. A manual blackout can therefore still block a day marked **Normal**.
- Today, past dates, dates beyond the period, inactive schedules and other fields stay unchanged. Calendar Manager never creates, edits or deletes daily tasks (`ScheduleTask`), changes settings, places or cancels orders, or modifies open positions.

**When does TAT use the dates?** After saving, Calendar Manager reads the database again to verify the changes. Our working assumption is that TAT picks up the new dates for future scheduling when TAT restarts or reloads its schedules during the nightly reset. TAT documents a [reset at midnight on the TAT computer’s local clock](docs/SOURCES.md#tat-scheduling). The exact timing of external changes remains unverified.

Calendar Manager never restarts TAT. **Reload from TAT** refreshes only Calendar Manager’s view. In a separately approved pilot, check the affected dates on each schedule in TAT after a TAT restart or the next nightly reset. A successful save alone cannot confirm that TAT will skip a trade.

## Read a synthetic schedule review

This example uses synthetic TEST schedules in 0.3.12. The schedule review requires a successful read from TAT. When working offline, choose **View dates** to inspect only your local calendar plan.

![The synthetic TEST review shows six dates to update on three active schedules and two preserved manual entries](site/images/review.png)

January 1 is already on schedule 1. Schedules 2 and 4 are missing it. The comparison counts one new date and the review proposes two additions for that date. **Schedules** lists the scope and **Dates kept** shows preserved manual entries. Proposed removals of app-owned dates have a separate count.

After saving, a result window shows the number of dates and schedules updated or explains a failure. Choose **OK** to close it. When the last read shows no changes for the save period, **Save to TAT** displays **Nothing to save** without writing. Use **Reload from TAT** if schedules may have changed elsewhere.

**Save to TEST** starts a write to the connected TEST database without another prompt. It appears when the target and ownership are verified, there are eligible changes, calendar coverage and sources are clear and the draft has no strategies or legacy schedule restriction. Plans with strategies require a review and typed confirmation even in TEST. The plan includes all active trade schedules and can remove app-owned dates. Choose **Review dates** to inspect the plan and use the full confirmation flow if you decide to save from the review. Saving from the exit or instance-change prompt, saving to LIVE and saving through eligible plans with warnings or legacy scope restrictions also require review and confirmation. For offline evaluation, leave real TEST and LIVE data disconnected. [Evaluation and write boundaries](SECURITY.md#evaluation-and-write-boundaries)

## Troubleshooting

| What you see | What to do |
|---|---|
| No TEST database found | Continue with the local calendar. |
| A prompt to read TAT | Choose **Work offline**. |
| No or inactive trade schedules | The calendar works offline. A connected review requires verified active trade schedules. Calendar Manager relies on existing schedules in TAT. |
| A date is missing | Check the New York period, the list filter, overrides and catalog coverage. |
| Multiple files, stale data, a conflict or unknown ownership | Stop and preserve the local state. Follow [recovery guidance](SECURITY.md#if-something-goes-wrong). |
| Windows blocks setup | Leave protection enabled. Check the [verification guide](INSTALL.md#verify-the-installer). |
