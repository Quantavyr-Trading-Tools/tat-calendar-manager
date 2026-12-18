# Windows desktop architecture

## Calendar and drafts

The per-user app uses C#, WPF and Windows SQLite. `Calendar.cs` loads the offline event catalog and applies validated intervals by source. `MarketDays.cs` calculates standard US options sessions. `Draft.cs` stores independent TEST and LIVE drafts with rules, day overrides and a save period of 30, 90, 180 or 365 days. Older drafts read as 90 days. The next local edit writes draft format 2.

`CalendarUi.cs` handles consent and optional startup refresh. `CalendarUpdates.cs` requests each enabled source independently from a fixed HTTPS URL with redirects disabled, a time limit and a 1 MiB decompressed response limit. `CalendarFeeds.cs` validates the structure, dates and coverage before replacement. The app saves a SHA-256 checksum, provider, UTC time, interval and normalized date/category pairs in one atomically replaced file per provider. The original response stays in memory. A local file lock serializes publication and the final calendar revision check through the TAT transaction. Network requests run outside the lock. A stale window must reopen and review changes.

Only Economy Facts refreshes automatically on a fresh profile. Its JSON adapter selects `items` with `slug` equal to `cpi` or `jobs`, requires `agency` and `dateSource` to equal `BLS` and `status` to equal `official`, and compares `at` in UTC with `date` at 08:30 in New York. The second provider slot and `Bls.txt` filename remain stable for upgrades. The checksummed provider field distinguishes old BLS dates from Economy Facts. `About.cs` shows sources, active modes, timestamps and license links. It opens only fixed links on user action.

Calendar decisions use New York dates. Given today's date, the eligible range is `today < date <= today + period`. This range applies to views, review and writes. Overrides and managed dates outside it retain their records. The app warns when the range runs past catalog coverage. Time passing never writes to the database.

## Read and compare

`Target.cs` looks for `test.db3` (TEST) and `data.db3` (LIVE) under `%LOCALAPPDATA%\Packages\TradeAutomationToolbox_*\LocalState` on a local fixed drive. `Access.cs` asks before opening a database. `Location.cs` shows the cached path and read time without opening it.

`Inventory.cs` validates the schema and reads active trade schedules. `ChangeSet.cs` computes the proposed changes across all active schedules. `Comparison.cs` counts distinct New York dates for the comparison banner, even when a date is missing from several schedules. A stale snapshot requires a new read. Unverified inventory and conflicting or ambiguous ownership block saving.

## Save and verify

`Workflow.cs`, `Access.cs` and `Dialogs.cs` handle review, write permission and exact instance confirmation. The same confirmation steps apply on exit and before changing instances. Both paths can keep the edits in the local draft.

`CalendarStore.cs` rechecks the target, schedule identities, New York date, period boundaries and daily tasks. For each affected date, `CalendarStore.Verify` blocks the entire save if a trade task or a task with an unclear type or start time is present. This synthetic-tested date check exempts only the exact non-trade types `EOD`, `Exit` and `System`. The running-task guard applies independently of type. Before updating blackout dates, it verifies a full backup. A new connection verifies the result. `Ledger.cs` associates app-owned dates with the file and schedule identities. After an interruption it compares the observed state with the prepared before and after states. Ambiguous results require investigation. See the [security boundaries and recovery guidance](../SECURITY.md).
