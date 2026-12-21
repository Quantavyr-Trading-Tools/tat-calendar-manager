# FAQ

## What is the difference between TEST and LIVE?

They select different local TAT databases and different drafts, ownership records and backups. TEST maps to `test.db3` and LIVE maps to `data.db3`. Check **TAT location** before approving a read. Use a disposable Windows profile without TAT for evaluation. [Evaluation and write boundaries](../SECURITY.md#evaluation-and-write-boundaries)

## Can one strategy skip a date while another keeps trading?

The local 0.3.12 build supports [strategy exceptions](../HOWTO.md#set-exceptions-for-a-strategy). Assign active schedules manually. A schedule shared by several trading templates still has one blackout list, so separate settings require distinct schedules. Changing a rule only changes the local draft. Plans with strategies require review and confirmation before saving to either instance.

## Does Save to TEST show a confirmation?

When the direct save is available, clicking **Save to TEST** starts a write to the connected database. Select **Review dates** to inspect the proposed additions, removals and affected schedules first. Saving from that review and saving to LIVE require write permission and exact instance confirmation. Every save uses the same backup and verification checks. [Synthetic schedule review](../HOWTO.md#read-a-synthetic-schedule-review)

## Can I plan dates without TAT or network requests?

Choose **Work offline** when prompted to read the database. In **Refresh Calendar**, clear **Refresh automatically at startup** and save the setting. Clear **Check GitHub for updates at startup** in **About & Sources** separately. Both startup checks have defaults on new profiles, so isolate network access before first launch for a fully offline evaluation. [Privacy and network requests](PRIVACY.md)

## Why is a date missing or disabled?

Check the save period, the list filter, overrides and source coverage. The period starts tomorrow in New York and includes its last day. The bundled calendar ends on December 31, 2027. [Planning period and coverage](../HOWTO.md#set-the-planning-period)

## What happens if a database write fails?

Stop further saves and preserve the local state. Verification can fail after a write commits. Keep the affected instance's drafts, ownership records, pending state and backups together for private review. [Recovery guidance](../SECURITY.md#if-something-goes-wrong)

## What if a calendar cache is unreadable?

Refresh the affected source in **Refresh Calendar**. The app checks whether the damaged file changed before replacing it. Files over 16 KiB never supply dates. If the file exceeds 1 MiB, close the app, set aside only the named calendar cache and restart before refreshing. Check file permissions if access failed. Leave ownership records and backups untouched. Other calendar sources can still refresh, but saving to TAT remains blocked until the cache issue is resolved.
