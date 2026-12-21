# Calendar sources

## Offline calendar and optional updates

Windows 0.3.12 loads a local baseline covering December 1, 2026 through December 31, 2027 in America/New_York. It combines [reviewed Fed and BLS dates](../desktop/termine.txt) with [US options rules](../desktop/MarketDays.cs). No Cboe CSV or downloaded holiday table ships with the app. **About & Sources** shows the application version, provider links, refresh modes and the last accepted update for each calendar.

| Calendar | Coverage and interpretation |
|---|---|
| Federal Reserve | FOMC first meeting days, rate decisions and strategy meetings. A rate decision falls on the second day of a monetary policy meeting. October 26–27, 2027 is a strategy meeting. Dates can be revised. [FOMC calendar](https://www.federalreserve.gov/monetarypolicy/fomccalendars.htm) · [November 12, 2026 revision](https://www.federalreserve.gov/newsevents/pressreleases/monetary20261112a.htm) |
| Cboe U.S. Options | [Options CSV](https://www.cboe.com/us/options/holidays/csv/) · [Hours and holidays](https://www.cboe.com/about/hours/us-options/). Only the regular session determines the category. Global and product-specific trading hours may differ. Local rules cover standard closures and short days. Check exceptional closures separately. |
| Bureau of Labor Statistics via Economy Facts | [Upcoming releases in JSON](https://economyfacts.us/releases/calendar.json) · [Provider methods](https://economyfacts.us/calendar/sources). Only Consumer Price Index and Employment Situation dates are used. Compare with the [BLS 2026](https://www.bls.gov/schedule/2026/home.htm) and [BLS 2027](https://www.bls.gov/schedule/2027/home.htm) schedules. |

Use [Refresh Calendar](../HOWTO.md#refresh-calendar) to select providers. A new profile automatically checks only Economy Facts at startup. Existing profiles keep saved settings. The old BLS selection now controls Economy Facts. Review the [Cboe terms](https://www.cboe.com/terms/) and [content permissions](https://www.cboe.com/use-of-content) before enabling Cboe. A request goes directly from your PC to Cboe. The app caches validated dates locally. Upgrades keep a previously enabled Cboe selection.

## Attribution and changes

Bureau of Labor Statistics via [Economy Facts](https://economyfacts.us/), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The license covers the Economy Facts compilation. We filter the file to the two monthly US releases and convert UTC timestamps to New York dates. See the [provider’s attribution and notices](https://economyfacts.us/developers). Fed and Cboe retain their own terms.

> BLS.gov cannot vouch for the data or analyses derived from these data after the data have been retrieved from BLS.gov.

## Data checks

On December 18, 2026 all 24 Economy Facts releases for 2027 matched the BLS calendar, including their 8:30 a.m. Eastern times. Its separate [history file](https://economyfacts.us/data/economic-calendar-history.csv) matched all 24 releases for 2026, including the [February revisions](https://www.bls.gov/bls/2025-lapse-revised-release-dates.htm). The app only downloads the upcoming calendar. It makes no direct BLS requests. Recheck dates after postponements or a failed update.

All 23 Cboe dates and regular-session hours matched the options page. The 2026 schedule had ten closures and two shortened days, the 2027 schedule ten closures and one shortened day. The Fed page provided 32 meeting days including two strategy days.

The [source record](source-review.json) stores SHA-256 digests of compact UTF-8 JSON with sorted category keys and arrays of offline dates or rule identifiers. The [build-time check](../desktop/tests/CheckCatalog.ps1) compares the three digests. [Calendar tests](../desktop/tests/CalendarFeedTests.cs) pin a separate digest of independently calculated market dates and their classifications. Builds and tests work offline.

The CSV parser reads the four columns after the double hash marker. It accepts regular hours of `None` or `09:30:00 - 13:00:00` and checks full years against expected sessions. Missing standard closures, duplicates and unknown hours reject the update. The Fed parser expects eight two-day meetings per year.

The Economy Facts parser accepts only `cpi` and `jobs` with official BLS dates. It requires one release of each type in every covered month and verifies the Eastern date and time. When the feed drops a past release from the current month, the app may retain that elapsed date from a previous calendar. Any missing future release in a covered month, duplicate, inconsistent time or shorter update horizon triggers a warning. Failed requests retain the last valid data for that provider.

The coverage warning uses the shortest confirmed horizon across all three groups. Individual events can appear beyond it. Check those dates manually. An empty date outside coverage gives no assurance about scheduled events.

## TAT scheduling

This independent app reads and can modify a local SQLite database. Review the [Trade Automation Toolbox terms](https://tradeautomationtoolbox.com/terms) and [write safeguards](../SECURITY.md#evaluation-and-write-boundaries) before considering a connection. The [project license](../LICENSE) grants rights to our code and documentation only. It grants no rights to third-party software, services or calendar data.

TAT documents that exact dates can bypass blackout dates. Calendar Manager blocks saving when an active schedule has exact dates or existing blackout dates cannot be parsed safely as comma-separated ISO dates. [TAT scheduled trades](https://support.tradeautomationtoolbox.com/hc/en-us/articles/43583658115603-Setting-up-Scheduled-Trades)

TAT describes a daily reset at midnight in the computer's time zone. Calendar Manager uses New York dates to set the save period. A verified database update establishes the saved data. When TAT will use an external change remains unverified. [TAT daily reset](https://support.tradeautomationtoolbox.com/hc/en-us/articles/43583652391187-Computer-Software-Brokerage-Questions)
