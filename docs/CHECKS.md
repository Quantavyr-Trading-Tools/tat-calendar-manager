# Commit and installer checks

## Set up each Windows clone once

Use a trusted checkout, PowerShell 7.3 or later with Roslyn, Git for Windows, Node.js with npm, Edge and the [Windows build prerequisites](../INSTALL.md#build-from-source). Review [the hook](../scripts/hooks/pre-commit) before enabling it. Check for an existing hooks path or custom pre-commit hook first. Preserve existing hooks if present.

```powershell
New-Item -ItemType Directory -Force build/site-tests | Out-Null
Copy-Item scripts/browser/package*.json build/site-tests/
npm ci --prefix build/site-tests --ignore-scripts --no-audit --no-fund
git config --local core.hooksPath scripts/hooks
git hook run pre-commit
```

Repeat the dependency setup when the browser lockfile changes. npm needs registry access or a populated cache. Git does not enable hooks in new clones automatically. The relative path applies to worktrees containing the hook. Push and pull request checks remain independent.

## Every commit and installer

The pre-commit hook runs against a temporary copy of the Git index. Stage all related changes together. A failed check blocks the commit. Correct the cause, stage the fix and retry. Never bypass a failed check. The installer command `.\desktop\Build.ps1` runs the same product checks on the working tree before Inno Setup. Always use this command for local packages.

| Check | Required result |
| --- | --- |
| Source and documentation | Staged whitespace passes for commits. Source rules, pinned actions, local links, anchors, version labels and all six release URLs agree. |
| User journey | Edge tests seven widths, including a no-script fallback. Exercise both strategy rules, reset, walkthrough, zoom, valid and changed downloads and simulated feedback. Never submit the form. |
| Windows app | Verify the catalog and run synthetic SQLite and WPF tests. Keep TEST and LIVE isolated. Preserve manual dates, daily tasks and unrelated fields. Stop on ambiguous ownership. |
| Release files | Compare the eight screenshots on the local Windows build machine. Investigate font or theme differences before updating images. Hosted CI checks references only for this step. Generate the binary inventory and checksum. Installer builds also verify the setup version and write its SHA-256 file. |

## Larger changes and publication

1. Follow the [quickstart](../README.md#quickstart) in a clean practice profile. Review the labels, warnings, download, verification, first launch and undo steps against the site, installation guide and FAQ. Update documentation, changelog, source records and test vectors together where affected.
2. Run `.\scripts\check.ps1` with registry access, then `git diff --check` and `git diff --cached --check`. Record failures and anything unverified. Offline checks cannot establish the latest dependency or hosted security status.
3. Use the [release checklist](RELEASE.md) for publication. Require the Windows and CodeQL results, security alerts review, isolated install, upgrade and removal tests and all six package digests. After an authorized publication, verify the live links and downloaded bytes against the release. Never infer availability from local files.
4. Keep funding controls disabled until explicit approval. Testing never authorizes publication, external messages or access to real TAT data.
