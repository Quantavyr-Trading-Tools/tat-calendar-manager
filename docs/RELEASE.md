# Release checklist

Use a clean Windows x64 checkout with Git, PowerShell 7 with Roslyn, [build prerequisites](../INSTALL.md#build-from-source) and Inno Setup 6. Review [the release notes](RELEASE-NOTES.md) and update all versioned references and synthetic screenshots before committing.

## Automatic publication on main

The [publication workflow](../.github/workflows/pages.yml) runs after a push to main in the public upstream repository. Enable GitHub Actions as the Pages source and allow the workflow to write releases and deploy to the github-pages environment. Configure the Actions secret `RELEASE_SECURITY_READ` with repository read access to contents, Actions, code scanning, secret scanning and Dependabot alerts. Keep it separate from the built-in token used for release writes. Missing permissions or checks block publication.

For an app release, increase both assembly versions and update the links, screenshots and notes before merging. The Windows push build and three CodeQL analyses must pass for the same current commit. A higher version triggers a clean archive build and an isolated installer test. The workflow compares six uploaded SHA-256 digests with local files before publishing the draft as a prerelease. It never replaces a published package. An unchanged version updates only Pages after checking the existing downloads. A lower version, orphaned tag or conflicting draft blocks publication.

After an interrupted upload, inspect the draft and resolve any conflict before rerunning the workflow. If only deployment failed, rerun failed jobs while the commit is still current. A failed deployment leaves the verified release available. Real database use remains a separate decision.

## Verify the project site

Complete the [commit and installer checks](CHECKS.md), including the one-time browser dependency setup, before packaging.

After updating AssemblyFileVersion, run `./scripts/CheckSite.ps1 -SyncVersion` to update the site version and release URLs. Review the diff, README, test limits, installation guide and release notes together. Run `./scripts/CheckSource.ps1` and `./scripts/CheckSite.ps1` before packaging. The checks use local files. Confirm the six public assets and tagged documentation after publication.

Windows CI runs `node scripts/CheckBrowser.cjs` with Edge and the locked Playwright Core dependency from scripts/browser installed outside the source tree. The tests intercept the feedback request. Never send live feedback during testing.

## Build from a commit

Use the current main commit and authenticate GitHub CLI with read access to repository security alerts and Actions. The release script checks the Windows push run and CodeQL results for C#, JavaScript and Actions on that commit. Missing results, API failures, open secret alerts and high or critical code or dependency alerts block packaging. The extracted archive also undergoes the online npm audit. Keep the release assets private until review is complete.

```powershell
.\scripts\New-Release.ps1 -Destination C:\temp\tcm-build
```

Choose a new short directory. Supply `-IsccPath` for a nonstandard compiler location. The script refuses uncommitted changes. It archives the current commit with Git, extracts it under `work`, runs the offline checks, builds an unsigned setup and checks release references. Local builds also compare all eight screenshots. GitHub Actions skips pixel comparisons because runner fonts and themes can differ. The instrumented test executable stays in the work directory. Check `build/desktop/coverage.json` there and investigate any decrease. The release directory appears only after package checks pass.

The output includes the named source ZIP, installer, CycloneDX JSON inventory, their SHA-256 files and draft notes. Build tools, timestamps and local Windows rendering can change binary output. Pin the toolchain for comparisons. This procedure reproduces the build steps without guaranteeing byte-identical installers. Review differences instead of blindly refreshing images.

## Independent verification

1. Follow [the checksum instructions](../INSTALL.md#verify-the-installer) for every asset. Extract the source ZIP again and run `.\scripts\check.ps1`, which includes the release checks. Review the local site with JavaScript enabled and disabled.
2. Run `.\desktop\tests\CheckInstaller.ps1` from the built work tree only in a clean disposable Windows profile. Test Windows 10 and 11 separately. Use the [isolated upgrade procedure](../desktop/README.md) to check a prior build with a separate application identity.
3. Review the inventory against the approved operating system and framework dependencies. Check source and binary provenance separately. Offline checks cannot determine current advisories. Review the pinned GitHub Actions and Inno Setup version on each release.
4. App and setup are unsigned. If signing becomes available, verify the approved publisher and timestamp on the signed app before packaging, sign the resulting setup and verify both with [CheckSignedBuild.ps1](../scripts/CheckSignedBuild.ps1) and the independently approved signing certificate thumbprint via `-PublisherThumbprint`. Windows trust validation may need network access. The unsigned beta is expected to fail this optional check. Rebuild the inventory and hashes from the final bytes and rerun the installer tests. Keep signing keys outside this repository.
5. Check privacy and provider terms, the reporting channel, the Pages configuration, the numeric tag and each public download link separately. Use `site/images/social.png` for the repository social preview. The release script never tags, publishes, uploads or installs. The main workflow handles publication separately.
