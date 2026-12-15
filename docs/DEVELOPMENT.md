# Development priorities

## Current architecture

Perenos uses .NET 10 and Avalonia 12 for a single application on Windows, Linux and macOS.
`Perenos.Core` owns USB, App Store and package operations. `Perenos.Presentation`
contains the shared MVVM models, demo backend, localization and platform-neutral
services. `src/Perenos` contains only the Avalonia shell, views and native UI adapters.
The interface uses Apple-inspired translucent panels and accessible light/dark palettes.
`AcrylicBlur` falls back to `Blur`; layouts remain usable without native transparency effects.

The Windows session protection contract remains unchanged: the old DPAPI entropy is
retained so the Perenos rename does not invalidate existing sessions. macOS stores the
passphrase in the login Keychain with a user-level ACL (`security -A`) and keeps the
encrypted ipatool session in a file keyring via the pinned engine patch
`build/patches/ipatool-macos-file-keyring.patch`: system-keychain ACLs follow the app
code signature and break ad-hoc re-signed updates (OSStatus -60006). A custom folder
selected by the user is never moved during migration. Do not replace
`LegacyProductFolderName` or the DPAPI entropy as part of cleanup.

## Developing and testing macOS from Windows

- The UI is Avalonia: run and test the whole interface on Windows
  (`dotnet run --project src/Perenos -- --demo`); macOS-specific adapters live in
  `Perenos.Core/Platform` and are exercised by `MacFact` integration tests.
- Every push runs the macOS suites on GitHub Actions macOS runners: the `MacFact` tests
  exercise the real login keychain through the `security` CLI (create, read, replace the
  passphrase item) and CI sanity-checks the built ipatool binary. Regression feedback
  arrives on Windows without owning a Mac.
- Live Apple sign-in, USB and Gatekeeper checks need a physical Mac: reach the M1 over SSH
  (VS Code Remote-SSH or JetBrains Gateway) plus macOS Screen Sharing from Windows; edit on
  Windows, build and run on the Mac.
- Cross-compiling the macOS engine from Windows is blocked: byteness/keyring compiles its
  1Password backend on darwin even with `CGO_ENABLED=0`, and 1password-sdk-go fails without
  CGO. macOS ipatool is therefore built on macOS (CI or the remote Mac) with native CGO.
- Rejected as a project pipeline: macOS VMs on Windows (OSX-KVM, Docker-OSX,
  VMware/VirtualBox guests) — Apple's license permits virtualizing macOS only on Apple
  hardware. Docker-OSX documents a Windows 11 + WSL2 nested-virtualization path with KVM,
  so a local accelerated guest is technically possible, but it stays an x86_64-only,
  license-gray personal sandbox, not a public project pipeline; Darling (macOS binary
  translation under Linux/WSL2) is experimental, x86_64-only and lacks securityd/keychain;
  osxcross needs the macOS SDK and a clang cross-toolchain with licensing caveats.

## Verification requirements

Run Core, ViewModel/Platform and Avalonia headless UI suites on Windows, Linux and macOS.
CI builds Windows x64/ARM64 and produces Linux x64 packages (`.deb` and `.tar.gz`).
It also packages both macOS RIDs with an ad-hoc development signature.
Releases include those packages only with an explicit `-test.dmg` suffix and warnings about
missing Developer ID and notarization. Stable Mac packages require configured Developer ID
and notarization credentials and use the regular filenames without `-test`.

Demo checks must cover transfer, purchase restoration, saving to the library,
installing from the library, theme changes and live language changes. Screenshots
used by the website must come from the current Avalonia demo, not the old WinUI UI.

A successful CI package does not prove USB or Apple Account compatibility. Before a
public macOS release, verify on a physical Mac and iPhone: discovery, trust, app list,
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
