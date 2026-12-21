# Windows desktop architecture

The WPF application combines a local calendar draft with a permissioned read of the selected TAT instance. A save is a separate action with its own validation and verification.

```mermaid
flowchart TD
    Catalog["Bundled calendar"] --> Plan["Local plan for the selected instance"]
    Sources["Validated calendar refresh"] --> Plan
    Draft["Separate TEST or LIVE draft"] --> Plan
    Database["Selected local TAT database"] --> Read["Approved read"]
    Read --> Compare["Compare active trade schedules"]
    Plan --> Compare
    Compare --> Save["Explicit save with instance-specific checks"]
    Save --> Backup["Recheck target, scope and tasks, then verify backup"]
    Backup --> Write["Update eligible future blackout dates"]
    Write --> Verify["Verify result and reconcile ownership ledger"]
```

[Developer guide](DEVELOPMENT.md) · [TEST and LIVE FAQ](FAQ.md) · [Safety and recovery](../SECURITY.md)

## Calendar and drafts

The per-user app uses C#, WPF and Windows SQLite. `Calendar.cs` loads the offline event catalog and applies validated intervals by source. `MarketDays.cs` calculates standard US options sessions. `Draft.cs` stores independent TEST and LIVE drafts with rules, day overrides and a save period of 30, 90, 180 or 365 days. Version 1 drafts read as 90 days. Global-only edits retain format 2. Format 3 appends sparse strategy rules, date exceptions, schedule bindings and a checksum. The reader rejects missing or duplicate entries and incomplete sections. Removing the last strategy returns to format 2.

`Strategies.cs` binds each assigned ID to the instance file identity and the schedule fingerprint excluding blackout dates. A changed or missing schedule blocks saving until its assignment is reviewed. New and unassigned schedules inherit global settings. For each schedule, a strategy date wins over a global date. Otherwise a strategy category replaces only its corresponding global rule. The union of effective blocking categories determines the day.

`CalendarUi.cs` handles consent and optional startup refresh. `CalendarUpdates.cs` requests each enabled source independently from a fixed HTTPS URL with redirects disabled, a time limit and a 1 MiB decompressed response limit. `CalendarFeeds.cs` validates the structure, dates and coverage before replacement. The app saves a SHA-256 checksum, provider, UTC time, interval and normalized date/category pairs in one atomically replaced file per provider. The original response stays in memory. A local file lock serializes publication and the final calendar revision check through the TAT transaction. Network requests run outside the lock. A stale window must reopen and review changes.

Economy Facts is the sole calendar source that refreshes automatically on a fresh profile. Its JSON adapter selects `items` with `slug` equal to `cpi` or `jobs`, requires `agency` and `dateSource` to equal `BLS` and `status` to equal `official`, and compares `at` in UTC with `date` at 08:30 in New York. The second provider slot and `Bls.txt` filename remain stable for upgrades. The checksummed provider field distinguishes old BLS dates from Economy Facts. `About.cs` shows sources, active modes, timestamps and license links. It opens only fixed links on user action.

Calendar decisions use New York dates. Given today's date, the eligible range is `today < date <= today + period`. This range applies to views, review and writes. Overrides and managed dates outside it retain their records. The app warns when the range runs past catalog coverage. Time passing never writes to the database.

## App release checks

The startup check in AppUpdates.cs is independent of the calendar and TAT read workflow. It defaults to enabled and stores the per-user preference in check-app-updates. It fetches the first 30 public GitHub releases and compares the highest stable or beta version with a vX.Y.Z tag against the running assembly version. A newer version creates a sidebar link to its release page for manual download and installation.

## Read and compare

`Target.cs` looks for `test.db3` (TEST) and `data.db3` (LIVE) under `%LOCALAPPDATA%\Packages\TradeAutomationToolbox_*\LocalState` on a local fixed drive. `Access.cs` asks before opening a database. `Location.cs` shows the cached path and read time without opening it.

`Inventory.cs` validates the schema and reads active trade schedules. `ChangeSet.cs` computes the proposed changes across all active schedules. Each date has separate recipient ID lists for additions and app-owned removals. The overview count never determines write targets. `Comparison.cs` counts distinct New York dates for the comparison banner, even when a date is missing from several schedules. A stale snapshot requires a new read. Unverified inventory and conflicting or ambiguous ownership block saving.

## Save and verify

`Workflow.cs`, `Access.cs` and `Dialogs.cs` handle review, write permission and exact instance confirmation. The main **Save to TEST** button can write directly when there are eligible changes, a current persistent draft, a verified TEST target and ownership, full catalog coverage, no source warnings and no strategies or legacy scope restriction. Strategy plans always use the full confirmation flow. Saves from review, exit or instance switches, saves to LIVE and eligible saves with warnings or legacy restrictions use the full confirmation flow. Both save paths use the same database checks and verification.

`CalendarStore.cs` rechecks the target, schedule identities, New York date, period boundaries and daily tasks. For each affected date, `CalendarStore.Verify` blocks the entire save if a trade task or a task with an unclear type or start time is present. This synthetic-tested date check exempts only the exact non-trade types `EOD`, `Exit` and `System`. The running-task guard applies independently of type. Before updating blackout dates, it verifies a full backup. A new connection verifies the result. `Ledger.cs` associates app-owned dates with the file and schedule identities. After an interruption it compares the observed state with the prepared before and after states. Ambiguous results require investigation. See the [security boundaries and recovery guidance](../SECURITY.md).
