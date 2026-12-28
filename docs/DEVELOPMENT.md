# Development priorities

## Current architecture

Perenos uses .NET 10 and Avalonia 12 for a single application on Windows, Linux and macOS.
`Perenos.Core` owns USB, App Store and package operations. `Perenos.Presentation`
contains the shared MVVM models, demo backend, localization and platform-neutral
services. `src/Perenos` contains only the Avalonia shell, views and native UI adapters.
See [SECURITY.md](../SECURITY.md) for session storage on each platform. Keep
the Windows DPAPI entropy and `LegacyProductFolderName` unchanged so existing
users retain their sessions. Never move a custom download folder during migration.

## macOS development and testing

- Develop the shared UI on Windows or Linux with `dotnet run --project src/Perenos -- --demo`.
  Build the macOS version of ipatool on a Mac with native CGO.
- On pull requests and pushes to `main`, [CI](../.github/workflows/ci.yml) runs the tests
  on an Intel Mac, checks the native ipatool binary and packages both Mac architectures.
- [MacAppTests](../tests/Perenos.Core.Tests/AppTests.macOS.cs) use a fresh
  `Perenos.Tests.<guid>` Keychain service for each test. Keep that isolation in new
  tests. CI prepares a temporary keychain and skips the two `MacKeychainFact` tests
  that write to it. Run the original `v1.12.0` tests in a separate macOS user account.

## Release checks

Perenos 1.12.1 uses the app code from 1.12.0 build 6. The updater compares
three version components, so every 1.12.0 build can detect 1.12.1. Use the
[UI guide](DESIGN.md) for design and keyboard checks, the
[compatibility audit](AUDIT-1.12.0.md) for migration risks and the
[packaging commands](../CONTRIBUTING.md#test-a-candidate-without-publishing)
to test a candidate before tagging it.

Set `PERENOS_UI_CAPTURES` to an empty output directory to render the restore tests
with Skia. Unset it for regular headless runs. Only demo fixtures belong in captures.

## Verification requirements

Run Core, ViewModel/Platform and Avalonia headless UI suites on Windows, Linux and macOS.
CI builds Windows x64/ARM64 and produces Linux x64 packages (`.deb` and `.tar.gz`).
It also packages both macOS RIDs with an ad-hoc development signature.
Releases include those packages only with an explicit `-test.dmg` suffix and warnings about
missing Developer ID and notarization. Stable Mac packages require configured Developer ID
and notarization credentials and use the regular filenames without `-test`.

Demo checks must cover transfer, purchase restoration, saving to the library,
installing from the library, theme changes and live language changes. Use current Avalonia
captures and follow the [media guidelines](MEDIA.md) for real-device screenshots.

A successful CI package does not prove USB or Apple Account compatibility. Before a
stable macOS release, verify on a physical Mac and iPhone: discovery, trust, app list,
purchase history, downloading, installation, cancellation, Keychain session restore,
and first launch on a clean Mac user account. Record the macOS, iPhone and iOS versions.
Do not attach purchased IPAs, credentials, full UDIDs or private keys.

## Next reliability work

- Expand real-device compatibility reports, including failures and account-region limits.
- Validate the Windows ARM64 package on physical hardware before publishing it.
- Keep the Windows installer migration isolated in tests; do not run migration checks
  against a user's real installation or data.
- Sign Windows binaries when an Authenticode certificate is available. Sigstore
  attestation proves build provenance, not the publisher's Windows identity.
- Keep website screenshots, two languages and platform requirements synchronized
  with the current app. Mac downloads appear only when matching signed DMGs or
  explicitly labeled `-test.dmg` development packages exist in the latest release.

See [CONTRIBUTING.md](../CONTRIBUTING.md) for local builds and
[docs/MEDIA.md](MEDIA.md) for screenshot requirements.
