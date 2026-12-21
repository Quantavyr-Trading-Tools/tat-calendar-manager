# Windows desktop development

**Want to use the app?** [Try the demo](https://quantavyr-trading-tools.github.io/tat-calendar-manager/#demo) or follow the [Windows installation guide](../INSTALL.md). You can skip the developer tools and scripts below.

## Build and test the app

See [build prerequisites, commands and output paths](../INSTALL.md#build-from-source), [architecture](../docs/ARCHITECTURE.md) and the [user guide](../HOWTO.md).

The build checks the embedded calendar against `docs/source-review.json`, embeds the root [MIT license](../LICENSE) in the WPF executable, compiles the app and runs synthetic SQLite and WPF tests. The test runner writes screenshots to `build/desktop/screenshots`. Keep generated binaries, screenshots from test runs and local data out of source control.

Use [CheckInstaller.ps1](tests/CheckInstaller.ps1) only in an isolated Windows test profile. It refuses to overwrite an existing installation. [CheckUpgrade.ps1](tests/CheckUpgrade.ps1) accepts `-IsccPath` and a private `-BaselineDirectory` containing the 0.3.3, 0.3.5, 0.3.6, 0.3.9, 0.3.10 or 0.3.11 executable and matching `Setup.iss`. It builds temporary installers with a separate application identity, compares installed payloads and removes the test installation without launching either version. Its data-preservation check covers only synthetic files next to the isolated installation under `build/upgrade-*`, including calendar settings and cache files. The app release tests use synthetic GitHub responses.

The Windows workflow builds and checks the installer on a fresh runner. It publishes no downloads. The [publication workflow](../docs/RELEASE.md) checks main pushes, publishes new versions and deploys only `site/` to Pages.

## Release review

The installer build runs `.\scripts\CheckRelease.ps1` automatically. On the local release machine it compares release links and the eight website screenshots with the synthetic WPF renders. Review visual differences before replacing images. Fonts and themes on another machine may affect the comparison.
