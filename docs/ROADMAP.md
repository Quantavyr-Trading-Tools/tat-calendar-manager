# Roadmap

The [Windows beta 0.3.12](RELEASE-NOTES.md) and the [project site](https://quantavyr-trading-tools.github.io/tat-calendar-manager/) are public. The app supports offline planning, source refresh, TEST and LIVE drafts, and review of proposed schedule changes. The [changelog](../CHANGELOG.md) records shipped behavior.

| Area | Open work |
| --- | --- |
| Installer verification | Check installation, updates and removal in a clean Windows profile for each release. The app and installer are unsigned. |
| Calendar coverage | Review the bundled calendar before extending coverage beyond December 2027. Keep source records and synthetic checks aligned with changed dates and coverage. |
| Release checks | Follow the [release checklist](RELEASE.md) for each version. Review workflow results, provider terms and privacy disclosures. After publication, verify the site links and all six downloads. |
| TAT compatibility | Any real instance evaluation requires a separate decision for that instance. We have not verified trade suppression or LIVE behavior. |

See the [developer guide](DEVELOPMENT.md) for local checks and [evaluation and write boundaries](../SECURITY.md#evaluation-and-write-boundaries) for the conditions that apply to real instances.
