# Roadmap

The Windows beta supports offline planning, source refresh, TEST and LIVE drafts, and review of proposed schedule changes. The [changelog](../CHANGELOG.md) records shipped behavior.

| Area | Open work |
| --- | --- |
| Installer verification | Run the standard setup and removal check in a clean, disposable Windows profile. The app and installer are unsigned. |
| Calendar coverage | Review the bundled catalog before extending it. Keep source records and synthetic checks aligned with changed dates and coverage. |
| Release checks | Confirm GitHub workflow and release behavior after publication is authorized. Review provider terms and privacy disclosures before publication. |
| TAT compatibility | Any real instance evaluation requires a separate decision for that instance. Fixture results leave real schemas and the time when TAT picks up external changes unverified. |

See the [developer guide](DEVELOPMENT.md) for local checks and [evaluation and write boundaries](../SECURITY.md#evaluation-and-write-boundaries) for the conditions that apply to real instances.
