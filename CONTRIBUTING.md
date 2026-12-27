# Contributing

Clone the repository and run the commands below from its root. Use the .NET 10 SDK
([global.json](global.json)) and **Go 1.26.12**. The build checks the exact Go version
and verifies the upstream archive and local patches against [build/ipatool.json](build/ipatool.json).

```bash
git clone https://github.com/kr0nsch/perenos-ios.git
cd perenos-ios
go env GOVERSION
```

If your Go installation supports toolchain selection, set `$env:GOTOOLCHAIN = 'go1.26.12'`
in PowerShell or `export GOTOOLCHAIN=go1.26.12` in Bash for this shell. Verify the
reported version again before building. Keep the Perenos application and its patched
engine together. The app expects the private `--perenos-stdin` interface.

Use the latest serviced .NET 10 SDK for packaging (10.0.405 was tested). This
application is self-contained. Older 10.0 SDKs restore at least runtime 10.0.16
for Perenos, and newer SDKs can select a later patch. Run a fresh restore after
changing SDKs. The Windows ZIP check reads `Perenos.runtimeconfig.json`.

## Build on your platform

Run the commands for your computer. Each packaging script writes to `artifacts/release`
and reads the default version from [Directory.Build.props](Directory.Build.props).
The release workflow passes the tag version explicitly.

| Platform | Build ipatool for local runs | Package the app |
|---|---|---|
| Windows x64, PowerShell 7 | `./build/Get-Ipatool.ps1` | `./build/build.ps1` |
| Linux x64, Bash | `bash build/get-ipatool.sh linux-x64` | `bash build/build-linux.sh` |
| macOS 15+ on Apple Silicon | `pwsh -File build/Get-Ipatool.ps1 -RuntimeIdentifier osx-arm64` | `bash build/build-macos.sh` |

- **Windows:** use Inno Setup 6 for the installer or pass `-SkipInstaller` for the portable ZIP only.
- **Linux:** install Python 3, a C compiler, `curl`, `tar`, `gzip`, `sha256sum` and `dpkg-deb`.
  The packaging script builds both archives and Debian packages. USB access requires `usbmuxd`.
  Linux support was added after the `v1.12.0` tag. Use `main` to build it.
- **macOS:** install Xcode Command Line Tools and PowerShell 7. On Intel use `osx-x64`.
  Linux and macOS builds of ipatool use native CGO. Build on the target OS.

## Run and test

Current macOS tests use a unique test-only Keychain service. Run tests from the
original `v1.12.0` tag under a separate macOS user to protect saved sessions.

```bash
dotnet run --project src/Perenos -- --demo
dotnet test Perenos.sln
```

Close the demo before running the tests. Omit `-- --demo` for a real device.
The solution includes Core, ViewModel and Avalonia headless tests.

## Guidelines

- Name the concrete change in the commit subject, e.g. `Keep the selected build when resuming an IPA download`.
  Add a body only when the reason or a limitation is not obvious from the diff.
- Keep the flow simple: a visible task, a clear current step and one primary action.
- Every user-visible string belongs in `src/Perenos.Presentation/Strings/Resources.resx`
  **and** `Resources.ru.resx`. Tests check resource parity and Avalonia template keys.
- Keep `README.md` (Russian), `README.en.md` (English) and both translations of the website in sync.
  `README.ru.md` is a compatibility link for bookmarks.
- Never log secrets or save Apple Account passwords or verification codes. Use the platform adapter for session keys.
- Device and App Store operations stay in `Perenos.Core` behind interfaces. UI-specific
  code belongs in `src/Perenos`, not in the shared view models.
- Do not change the old DPAPI entropy or legacy migration identifiers during cleanup.
- Run tests before opening a pull request. If you change USB code, report which physical
  iPhone, computer, OS and iOS versions you used.

## Help without writing code

- [Report a successful transfer](https://github.com/kr0nsch/perenos-ios/issues/new?template=compatibility_report.yml)
  with device models, OS versions and Perenos version. Never attach IPAs, account details
  or full device identifiers.
- [Report a bug](https://github.com/kr0nsch/perenos-ios/issues/new?template=bug_report.yml)
  with reproduction steps and a log you have checked for personal information.
- [Suggest an improvement](https://github.com/kr0nsch/perenos-ios/issues/new?template=feature_request.yml)
  by describing the task and the obstacle.
- Improve instructions, translations or accessibility. Include every resource key and
  preserve numeric placeholders such as `{0}`.

## Screenshots, demos and website

Follow [docs/MEDIA.md](docs/MEDIA.md). Use the isolated Avalonia demo for walkthroughs.
Real-device screenshots must not expose account details, device identifiers or personal paths.

The [project website](site/README.md) has Russian and English pages. It is built with
`python site/build.py`; the Pages workflow validates pull requests and deploys `main`.
With Node.js 24 and Python 3.12+ on `PATH`, run `npm ci` and `npm run test:site`.
If Microsoft Edge is not installed at a detected Windows path, install a browser
with `npx playwright install chromium` or set `PERENOS_BROWSER_EXECUTABLE` to a
compatible browser. Run the catalog tests with
`python -B -m unittest discover -s scripts -p test_update_app_catalog.py`.
Website-only changes do not need a new app release.

## Releasing

### Rebuild 1.12.0 without publishing

The public version stays at `1.12.0`. Use `PerenosBuild` in `Directory.Build.props`
for the build number. On GitHub Actions, dispatch the release workflow on the
candidate commit's branch with `version=1.12.0` and `artifacts_only=true` (default).
Keep the published tag, packages and checksum file intact.
GitHub tracks each file's [download count](https://docs.github.com/en/rest/releases/assets)
separately. For manual distribution, include the build number in the filenames and
generate a matching checksum file with a unique name. Avoid [replacing assets](https://cli.github.com/manual/gh_release_upload)
with `--clobber`, which deletes the existing files first. Build in a clean checkout
because packaging recreates the release directory. Verify the packages in PowerShell.

```powershell
./build/Test-Release.ps1 -Directory artifacts/release -Version 1.12.0
./tests/Test-ReleaseValidation.ps1
go run golang.org/x/vuln/cmd/govulncheck@v1.11.0 -mode=binary ./artifacts/tools/win-x64/ipatool.exe
```

The original updater compares three version components. Installing another 1.12.0 build over the
original release requires a manual update. Check sign-in, session persistence, USB,
library preservation and rollback on real hardware before distributing this build.
See the [audit and platform checklist](docs/AUDIT-1.12.0.md).

### New release versions

1. Update `Directory.Build.props`, `CHANGELOG.md` and version references in both READMEs and the website.
2. Check the Windows, Linux and macOS CI jobs, including the .NET suites and website tests.
3. Tag the commit: `git tag v1.2.3 && git push origin v1.2.3`.
4. The [release workflow](.github/workflows/release.yml) builds Windows x64, Linux x64/ARM64 and
   macOS Intel/Apple Silicon packages with checksums and Sigstore attestations. Without Apple signing credentials, macOS packages are explicitly named
   `-test.dmg` and described as unnotarized development builds. When the required secrets are configured
   and `vars.MACOS_SIGNING_ENABLED` is `true`, regular filenames are reserved for Developer ID-signed,
   notarized DMGs. A stable Mac release additionally requires a physical-device check.
