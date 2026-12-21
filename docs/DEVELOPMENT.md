# Developer guide

Use the Windows prerequisites and a short local checkout path from the [build instructions](../INSTALL.md#build-from-source). Work in an isolated Windows profile and use synthetic fixtures. See the [contribution guide](../CONTRIBUTING.md) for pull request expectations.

## Run the checks

Use PowerShell 7 with Roslyn and install Node.js with npm. From the repository root, run the following commands.

```powershell
.\scripts\check.ps1
git diff --check
git diff --cached --check
```

The check script checks source rules and site links, runs npm audit, builds the WPF app and runs synthetic SQLite and UI checks before building the installer. It verifies the setup version and SHA-256 without running the installer. It also generates a CycloneDX dependency inventory. The executable is in `build/desktop/` and synthetic renders are under `build/desktop/screenshots/`.

Install Inno Setup 6 and prepare the [Edge test dependencies](CHECKS.md) before running the checks. See the [desktop build notes](../desktop/README.md) for installer and upgrade check prerequisites. Local installer builds run [CheckRelease.ps1](../scripts/CheckRelease.ps1) automatically to check versioned references and compare the eight site screenshots against fresh synthetic renders. GitHub Actions checks references only. See the [release checklist](RELEASE.md) for package verification.

For local checks without registry access, run `.\scripts\CheckSource.ps1`, `.\scripts\CheckSite.ps1` and `.\desktop\Build.ps1 -SkipInstaller`. A current dependency audit requires access to the npm registry. An offline run cannot confirm the latest advisory status. See the [release checklist](RELEASE.md) for the separate Edge tests and GitHub security checks.

## Measure method coverage

Use PowerShell 7 with its bundled Roslyn parser.

```powershell
.\desktop\Build.ps1 -MeasureCoverage -SkipInstaller
```

Open `build/desktop/coverage.json` for the count, percentage and missed entries. The report measures method and constructor entries with block bodies in production source compiled into the main test process. Branches, properties, lambdas and work in child processes are outside this metric.

## Find the relevant code

| Change | Entry points |
| --- | --- |
| WPF views and prompts | `desktop/Main.xaml`, `Views.cs`, `Workflow.cs`, `Dialogs.cs` |
| Calendar dates, provider refresh and local rules | `desktop/Calendar.cs`, `MarketDays.cs`, `CalendarFeeds.cs`, `CalendarUpdates.cs`, `Draft.cs` |
| Target detection, comparison and writes | `desktop/Target.cs`, `Inventory.cs`, `ChangeSet.cs`, `CalendarStore.cs`, `Ledger.cs` |
| Test fixtures and checks | [desktop/tests](../desktop/tests), [scripts/check.ps1](../scripts/check.ps1) |
| Embedded calendar and source review | [desktop/termine.txt](../desktop/termine.txt), [docs/source-review.json](source-review.json), [source notes](SOURCES.md) |

Keep date calculations deterministic in New York time and exercise boundaries with a known test date. Update calendar data, source records and related tests together. Keep TEST and LIVE isolated in fixtures. Review target, scope and ownership guards for changes to the save path. [Architecture](ARCHITECTURE.md) · [Safety boundaries](../SECURITY.md#evaluation-and-write-boundaries)

The [Windows workflow](../.github/workflows/desktop.yml) defines the Windows build and installer checks. It has no upload step.
