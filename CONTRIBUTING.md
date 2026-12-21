# Contributing to TAT Calendar Manager

Use a clean Windows profile and synthetic examples. Keep real TAT files, broker data, backups, logs, personal paths and screenshots of real installations out of reports and changes. Follow the [security reporting guidance](SECURITY.md#report-a-vulnerability) for sensitive findings.

For a **bug**, include the app version, Windows version, minimal steps and the expected and observed behavior. For a **calendar correction**, include the release, category, old and proposed New York dates, official public source and revision date. Specify the product and session when applicable.

See the [developer guide](docs/DEVELOPMENT.md) for the code layout and local verification, and the [code of conduct](CODE_OF_CONDUCT.md) for participation in project discussions.

## Before opening a pull request

Enable the [commit and installer checks](docs/CHECKS.md) once per clone. They run locally before each commit and installer build.

- Keep changes focused and explain the behavior change. Cover any new regression case with synthetic data.
- Preserve the [instance and write boundaries](SECURITY.md#evaluation-and-write-boundaries). Stop on ambiguous ownership or a stale review.
- Keep calendar decisions deterministic. Update the catalog, source record, documentation, relevant protocol and test vectors together. Investigate digest changes before accepting them.
- From the repository root, run `.\scripts\check.ps1`, `git diff --check` and `git diff --cached --check`. Include the results. Test packaging changes in an isolated Windows profile.
- Update the guidance and changelog for user-visible changes. Keep generated binaries, test output and local state out of the pull request.
