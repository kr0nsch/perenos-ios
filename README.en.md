<p align="center"><img src="assets/logo.png" width="72" alt="Perenos logo — an iPhone app transfer tool"></p>
<h1 align="center">Perenos — transfer apps to a new iPhone</h1>
<p align="center"><b>Your familiar apps, on your new iPhone.</b></p>
<p align="center">Restore App Store purchases unavailable in Russia and keep your own IPA library.<br>Free, open-source software for Windows and macOS, without jailbreak.</p>

<p align="center">
  <a href="https://github.com/kr0nsch/perenos-ios/releases/latest"><b>Download for Windows</b></a> ·
  <a href="https://kr0nsch.github.io/perenos-ios/en/"><b>Project website</b></a> ·
  <a href="https://t.me/perenos_ios"><b>Telegram channel</b></a> ·
  <a href="README.md">Русский</a>
</p>

<p align="center">
  <a href="https://github.com/kr0nsch/perenos-ios/releases/latest"><img src="https://img.shields.io/github/v/release/kr0nsch/perenos-ios?label=Release" alt="Latest release"></a>
  <a href="https://github.com/kr0nsch/perenos-ios/actions/workflows/ci.yml"><img src="https://github.com/kr0nsch/perenos-ios/actions/workflows/ci.yml/badge.svg" alt="Build and tests"></a>
  <img src="https://img.shields.io/badge/Windows%2010%2B%20%C2%B7%20macOS%2015%2B-Avalonia-7053d9" alt="Windows 10+, macOS 15+, Avalonia">
  <a href="LICENSE"><img src="https://img.shields.io/badge/MIT-open%20source-27765e" alt="MIT open-source license"></a>
  <a href="https://t.me/perenos_ios"><img src="https://img.shields.io/badge/Telegram-channel-2CA5E0?logo=telegram&amp;logoColor=white" alt="Official Perenos Telegram channel"></a>
</p>

<p align="center"><img src="docs/media/demo-en-light.gif" alt="Perenos: selecting and installing apps on a new iPhone, real app window recording" width="942"></p>
<p align="center"><sub>A recording of Perenos 1.10.0, not a mock-up. Devices and account are fictional; the lists show real Russian app titles. <a href="docs/media/full-en-light.mp4">Watch the full video</a>.</sub></p>

## What is Perenos

Perenos (Russian: «Перенос», “transfer”) is a free, open-source program for Windows and macOS that transfers apps between iPhones over USB and restores App Store purchases unavailable in the Russian storefront — VK Music, Avito, SberBank Online, T-Bank, LinkedIn, Spotify and others. It downloads original packages from Apple's servers, saves IPAs to a library on your computer, works without jailbreak, and never changes the region or account on your iPhone.

| Item | Value |
|---|---|
| Purpose | Transfer apps between iPhones, restore App Store purchases, keep an IPA library |
| Platforms | Windows 10 (2004+) and Windows 11; macOS 15+ on Apple Silicon and Intel |
| Price | Free, no ads or subscriptions |
| License | [MIT](LICENSE), open source |
| Interface languages | Russian and English |
| Current version | 1.11.0 (28 November 2026) — [changelog](CHANGELOG.md) |
| Developer | [kr0nsch](https://github.com/kr0nsch) |
| Website | [kr0nsch.github.io/perenos-ios](https://kr0nsch.github.io/perenos-ios/en/) |
| Telegram | [Official channel @perenos_ios](https://t.me/perenos_ios) — releases, changelogs and feedback |

## Live screenshots

The 1.6.0-style interface with a real iPhone: actual apps, icons and sizes from the connected device. The device name is hidden; apps and data were not modified.

<p align="center">
  <img src="docs/screenshots/real/real-apps-en-US-Light.png" alt="Real iPhone apps in the Perenos transfer list, light theme" width="720">
</p>
<p align="center">
  <img src="docs/screenshots/real/real-apps-en-US-Dark.png" alt="Real iPhone apps in the Perenos transfer list, dark theme" width="720">
</p>

> [!IMPORTANT]
> Perenos downloads **original apps from Apple's servers**, not copies from file-sharing sites. Apps must already belong to your Apple Account. Perenos does not bypass FairPlay, unlock other people's paid purchases, or change the region or account on your iPhone.

## Download and get started

### 1. Install Perenos

Choose a package from the [latest release](https://github.com/kr0nsch/perenos-ios/releases/latest):

- **`Perenos-<version>-setup-x64.exe`** — the recommended installer for Windows 10 version 2004+ or Windows 11.
- **`Perenos-<version>-portable-x64.zip`** — no installation required. Extract it and run `Perenos.exe`; settings stay in `Data` beside the app.

To connect an iPhone on Windows, install [Apple Devices](https://apps.microsoft.com/detail/9NP83LWLPZ9K) or iTunes.

**On Mac:** Perenos supports macOS 15+ on Apple Silicon and Intel. Choose `Perenos-<version>-macos-arm64-test.dmg` for Apple Silicon or `Perenos-<version>-macos-x64-test.dmg` for Intel.

**These are ad-hoc signed test DMGs, without Developer ID or Apple notarization.** Gatekeeper may warn about an unidentified developer. First launch on a physical Mac and operations with a real iPhone have not been verified. Stable packages without the `-test` suffix will be available after Developer ID signing, notarization and hardware checks. You can also [build from source](#build-from-source).

### 2. Connect your iPhone

Connect the phone over USB, unlock it and tap **Trust**. You can connect the old and new iPhone together or one after the other. On Mac, allow the connection in Finder.

### 3. Choose a task

| Workflow | What it does |
|---|---|
| **New iPhone** | Select apps on the old phone and install only what you need on the new one. |
| **Update or restore** | Find your App Store purchases and install the latest versions Apple offers your account. |
| **Library** | Save original IPAs on your computer and install them later. |

To download or update apps, sign in to the purchaser's Apple Account **on the computer**. You do not need to change the account on the iPhone.

<p align="center"><img src="docs/media/restore-en-light.gif" alt="Restoring App Store purchases unavailable in Russia with Perenos" width="942"></p>
<p align="center"><sub>A real restoration workflow recorded in Perenos 1.10.0. Accounts and devices are fictional; apps are real Russian service titles.</sub></p>

## Restore VK Music, Avito and other App Store purchases

1. Open **Restore apps** and sign in to the purchaser's Apple Account on the computer.
2. Wait for the purchase history. Nothing is selected automatically.
3. Search by name: purchases and catalog candidates share one list, without filters. Search accepts a name, an App Store link, a numeric ID or a bundle identifier.
4. Select the apps and click **Continue → Install**.

A **catalog** badge marks a candidate, not proof of ownership: Apple checks the license when downloading. History may be incomplete after a region change, and Apple may stop serving an app or a specific version.

The [`russian-app-catalog.json`](catalog/russian-app-catalog.json) catalog lists 726 entries, including clones and republished versions of Russian services — Sber, Alfa-Bank, VTB, VK, T-Bank and others; 464 of them were not found in the Russian storefront at the recorded check date (19 November 2026). It is not an official Apple registry or a guarantee of restoration.

## What's new in 1.11

- **Seamless auto-update.** Perenos checks GitHub in the background at startup and every 6 hours, downloads the package for its platform, verifies its SHA-256 against the release `SHA256SUMS.txt` and installs it while idle, then relaunches: the Windows installer runs silently without UAC, the portable version swaps its folder with rollback on failure. The "Automatic updates" toggle is in Settings; test macOS builds open for manual install.
- **macOS sign-in without keychain dialogs.** The ipatool session lives in an encrypted file keyring and survives updates; the "Keychain Error (-60006)" is fixed. Updating from 1.10.x requires a one-time sign-in again.

## What's new in 1.10

- **Pick a build version.** A "Version" button on each app row opens the available builds with version number, release date and minimum iOS — before downloading. The chosen build is used for the download.
- **"Requires iOS N".** If the connected iPhone runs an older iOS than the app requires, the row shows a warning.
- **Offloaded apps.** Apps offloaded by iOS (icon present, package removed) are marked "Offloaded — reinstall".
- **Resume after restart.** Interrupted downloads continue where they left off; the library shows a "Resume interrupted downloads" button.
- **Hotkeys and quick click.** Ctrl+F search, F5 rescan, Enter continue; double-click a row to install just that app.
- **Update check.** Settings check for new Perenos and ipatool versions; an update downloads only after a SHA-256 check.
- **Wi-Fi and multiple accounts.** A Wi-Fi-synced iPhone is discovered alongside USB; several Apple Accounts are kept in isolated sessions with quick switching in Settings.

Fixed in 1.10.1–1.10.2: Apple Account sign-in no longer fails with a TLS handshake timeout (the ipatool engine is built with Go 1.26.5 again; release 1.10.0 was withdrawn), and the version list load can be cancelled — the row's Version button unblocks immediately.

## IPA library: save apps and install them later

Choose **Library → Add apps from an iPhone** to save apps on your computer. Later, choose **Install saved apps on an iPhone**. In Settings, you can choose a folder and add your own `.ipa` files from trusted sources **with a valid license and signature**.

Perenos reads package metadata, shows version and size, and checks iOS compatibility. Installing a saved IPA does not require signing in again on the computer, but **iOS may still request the purchaser's Apple Account on first launch or update**.

## What Perenos does and does not do

| Perenos does | Perenos does not |
|---|---|
| Downloads original Apple packages available to your account | Does not download other people's paid apps or purchases you never owned for free |
| Transfers and updates apps, installs IPAs | Does not bypass licenses, FairPlay or Apple's regional restrictions |
| Works locally over USB or Wi-Fi, without jailbreak | Does not transfer messages, documents or app settings |
| Checks package versions and compatibility | Does not guarantee that every IPA launches or every purchase can be restored |

Restore app data through iCloud, a backup or the app's own synchronization.

## FAQ

### How do I transfer apps to a new iPhone without iCloud?

Connect both iPhones to your computer over USB, open Perenos and select the apps you need. Perenos downloads original packages from Apple's servers and installs them on the new iPhone. Messages, photos and app data move separately — via iCloud, a backup or the app's own synchronization.

### Can I install apps removed from the Russian App Store?

Yes, if they belong to your Apple Account. Perenos finds them in your purchase history and downloads original versions from Apple's servers — for example VK Music, Avito, SberBank Online, T-Bank, LinkedIn and Spotify. A catalog entry is not a guarantee: Apple checks the license when downloading.

### Do I need to change my Apple ID region or the account on my iPhone?

No. You sign in to the purchaser's Apple Account only on the computer, inside Perenos. The account, region and settings on your iPhone stay unchanged.

### Do I need a jailbreak to install IPAs?

No. Perenos works with a regular iPhone over USB; it does not hack iOS or bypass FairPlay. IPAs install as ordinary Apple Account purchases, and iOS may ask for the purchaser's account on first launch.

### Can I download an IPA and install it later?

Yes. Library mode saves original IPAs to your computer with metadata, version and iOS compatibility checks. Later, choose **Install saved apps on an iPhone**. No second sign-in on the computer is required.

### Is Perenos free?

Yes. Perenos is free under the MIT license, with no ads, subscriptions or hidden telemetry. The source code is open on GitHub; releases ship with SHA-256 checksums and Sigstore build provenance attestations.

### Does Perenos work on macOS?

Yes, macOS 15+ on Apple Silicon and Intel is supported. Today the builds are ad-hoc signed test DMGs without Apple notarization; stable packages will follow Developer ID signing and physical Mac checks.

### Can I pick an older app version?

Yes. The "Version" button on an app row lists available builds with version number, release date and minimum iOS; the chosen build downloads instead of the latest. Apple may not serve very old builds or builds incompatible with your iPhone.

### What if a download is interrupted or the computer restarts?

Unfinished downloads are kept in a journal and resume where they left off. The library shows a "Resume interrupted downloads" button; already-downloaded parts are not fetched again.

### Does Perenos work over Wi-Fi without a cable?

An iPhone with Wi-Fi sync enabled is discovered alongside USB connections. Initial trust and unlocking the device are still required; USB is more reliable for large packages.

### Can I use several Apple Accounts?

Yes. Perenos keeps several Apple Accounts in isolated sessions and lets you switch between them quickly in Settings without leaving the app.

### How is Perenos different from iMazing?

Perenos is a free, open-source program focused on transferring apps between iPhones, restoring App Store purchases and keeping an IPA library. It does not manage files, photos or device backups.

## Verify it yourself

| What to verify | Where to look |
|---|---|
| Source code and license | [Repository](https://github.com/kr0nsch/perenos-ios) and [MIT](LICENSE) |
| Tests and builds | [237 tests and Windows/macOS packages in CI](https://github.com/kr0nsch/perenos-ios/actions/workflows/ci.yml) |
| Package provenance | `SHA256SUMS.txt` and Sigstore attestations in [releases](https://github.com/kr0nsch/perenos-ios/releases) |
| Demo authenticity | [Real window captures and verifiable source frames](docs/MEDIA.md), not edited mock-ups |

## Privacy and trust

- No Perenos server, ads, subscription or hidden telemetry.
- The open-source **ipatool**, built from a pinned checksum-verified snapshot, handles sign-in and Apple downloads.
- Perenos does not store your password. The session is protected by **Windows DPAPI**; on macOS by an encrypted file whose key lives in the login Keychain.
- The first sign-in can take several minutes while ipatool prepares Apple's local authentication components.
- Automatic updates check GitHub in the background and install new versions seamlessly: the package is verified against the release SHA256SUMS.txt, applied while idle and relaunched; the "Automatic updates" toggle lives in Settings.
- IPAs can contain the purchaser's email — **do not publish your IPAs**.

Releases include `SHA256SUMS.txt` and Sigstore build provenance. Verify a download with:

```bash
gh attestation verify <downloaded-file> -R kr0nsch/perenos-ios
```

Sigstore proves build provenance, not a Windows Authenticode or Apple Developer ID publisher signature, and not Apple notarization. See [SECURITY.md](SECURITY.md).

<a id="build-from-source"></a>
<details>
<summary><b>For developers: build, tests and architecture</b></summary>

### Build from source

Install **.NET 10 SDK**, **Go 1.26.5** and PowerShell. Inno Setup 6 is also needed for the Windows installer.

```powershell
git clone https://github.com/kr0nsch/perenos-ios.git
cd perenos-ios
./build/Get-Ipatool.ps1
dotnet run --project src/Perenos -- --demo
```

On macOS 15+, you also need Xcode Command Line Tools and PowerShell 7. The engine is built with native CGO; macOS ipatool is not built from Windows.

```bash
brew install dotnet go
brew install --cask powershell
pwsh build/Get-Ipatool.ps1 -RuntimeIdentifier osx-arm64
dotnet run --project src/Perenos -- --demo
bash build/build-macos.sh 1.11.0 osx-arm64
```

For Intel, replace `osx-arm64` with `osx-x64`. Without `MACOS_SIGN_IDENTITY`, the package is ad-hoc signed for development. Set a Developer ID and `MACOS_NOTARY_PROFILE` to enable notarization for public distribution.

### Verification

```bash
dotnet test Perenos.sln
npm ci
npm run test:site
```

The project has Core, ViewModel/Platform and Avalonia headless tests. `build/Demo-Check.ps1` also exercises Windows UI through UI Automation, including the compact layout. Demo data is isolated from real settings and accounts.

**Demo verification does not replace physical USB and Apple Account checks.** The cross-platform version needs separate USB checks on Windows and macOS, and the signed DMG needs a first-launch check on a clean Mac user account. See [development priorities](docs/DEVELOPMENT.md).

The solution is split into `Perenos.Core` (USB, Apple and IPA), `Perenos.Presentation` (shared MVVM, localization and demo) and `Perenos` (the Avalonia interface).

</details>

## Statistics

Downloads of each release's packages according to GitHub — the badges update automatically:

| Release | Date | Downloads |
|---|---|---|
| [v1.11.0](https://github.com/kr0nsch/perenos-ios/releases/tag/v1.11.0) | 2026-11-28 | ![Downloads v1.11.0](https://img.shields.io/github/downloads/kr0nsch/perenos-ios/v1.11.0/total?label=) |
| [v1.10.2](https://github.com/kr0nsch/perenos-ios/releases/tag/v1.10.2) | 2026-11-24 | ![Downloads v1.10.2](https://img.shields.io/github/downloads/kr0nsch/perenos-ios/v1.10.2/total?label=) |
| [v1.10.1](https://github.com/kr0nsch/perenos-ios/releases/tag/v1.10.1) | 2026-11-24 | ![Downloads v1.10.1](https://img.shields.io/github/downloads/kr0nsch/perenos-ios/v1.10.1/total?label=) |
| [v1.9.0](https://github.com/kr0nsch/perenos-ios/releases/tag/v1.9.0) | 2026-11-19 | ![Downloads v1.9.0](https://img.shields.io/github/downloads/kr0nsch/perenos-ios/v1.9.0/total?label=) |
| [v1.8.1](https://github.com/kr0nsch/perenos-ios/releases/tag/v1.8.1) | 2026-11-18 | ![Downloads v1.8.1](https://img.shields.io/github/downloads/kr0nsch/perenos-ios/v1.8.1/total?label=) |
| [v1.8.0](https://github.com/kr0nsch/perenos-ios/releases/tag/v1.8.0) | 2026-11-16 | ![Downloads v1.8.0](https://img.shields.io/github/downloads/kr0nsch/perenos-ios/v1.8.0/total?label=) |
| [v1.7.2](https://github.com/kr0nsch/perenos-ios/releases/tag/v1.7.2) | 2026-11-11 | ![Downloads v1.7.2](https://img.shields.io/github/downloads/kr0nsch/perenos-ios/v1.7.2/total?label=) |
| [v1.7.1](https://github.com/kr0nsch/perenos-ios/releases/tag/v1.7.1) | 2026-11-11 | ![Downloads v1.7.1](https://img.shields.io/github/downloads/kr0nsch/perenos-ios/v1.7.1/total?label=) |
| [v1.7.0](https://github.com/kr0nsch/perenos-ios/releases/tag/v1.7.0) | 2026-11-11 | ![Downloads v1.7.0](https://img.shields.io/github/downloads/kr0nsch/perenos-ios/v1.7.0/total?label=) |
| [v1.6.0](https://github.com/kr0nsch/perenos-ios/releases/tag/v1.6.0) | 2026-11-10 | ![Downloads v1.6.0](https://img.shields.io/github/downloads/kr0nsch/perenos-ios/v1.6.0/total?label=) |
| [v1.5.0](https://github.com/kr0nsch/perenos-ios/releases/tag/v1.5.0) | 2026-11-08 | ![Downloads v1.5.0](https://img.shields.io/github/downloads/kr0nsch/perenos-ios/v1.5.0/total?label=) |
| [v1.4.0](https://github.com/kr0nsch/perenos-ios/releases/tag/v1.4.0) | 2026-11-08 | ![Downloads v1.4.0](https://img.shields.io/github/downloads/kr0nsch/perenos-ios/v1.4.0/total?label=) |
| [v1.3.1](https://github.com/kr0nsch/perenos-ios/releases/tag/v1.3.1) | 2026-11-08 | ![Downloads v1.3.1](https://img.shields.io/github/downloads/kr0nsch/perenos-ios/v1.3.1/total?label=) |
| [v1.3.0](https://github.com/kr0nsch/perenos-ios/releases/tag/v1.3.0) | 2026-11-06 | ![Downloads v1.3.0](https://img.shields.io/github/downloads/kr0nsch/perenos-ios/v1.3.0/total?label=) |
| [v1.2.0](https://github.com/kr0nsch/perenos-ios/releases/tag/v1.2.0) | 2026-11-03 | ![Downloads v1.2.0](https://img.shields.io/github/downloads/kr0nsch/perenos-ios/v1.2.0/total?label=) |
| [v1.1.1](https://github.com/kr0nsch/perenos-ios/releases/tag/v1.1.1) | 2026-11-01 | ![Downloads v1.1.1](https://img.shields.io/github/downloads/kr0nsch/perenos-ios/v1.1.1/total?label=) |
| [v1.1.0](https://github.com/kr0nsch/perenos-ios/releases/tag/v1.1.0) | 2026-10-27 | ![Downloads v1.1.0](https://img.shields.io/github/downloads/kr0nsch/perenos-ios/v1.1.0/total?label=) |
| [v1.0.0](https://github.com/kr0nsch/perenos-ios/releases/tag/v1.0.0) | 2026-10-26 | ![Downloads v1.0.0](https://img.shields.io/github/downloads/kr0nsch/perenos-ios/v1.0.0/total?label=) |
| **All releases** | — | ![Total downloads](https://img.shields.io/github/downloads/kr0nsch/perenos-ios/total?label=) |

### Repository stars

[![Repository stars](https://img.shields.io/github/stars/kr0nsch/perenos-ios?style=social)](https://github.com/kr0nsch/perenos-ios/stargazers)

[![Star history chart](https://api.star-history.com/svg?repos=kr0nsch/perenos-ios&type=Date)](https://star-history.com/#kr0nsch/perenos-ios&Date)

## Help and contribute

[Telegram channel](https://t.me/perenos_ios) · [Feedback bot](https://t.me/perenos_ios_bot) · [Report a bug](https://github.com/kr0nsch/perenos-ios/issues/new?template=bug_report.yml) · [Report compatibility](https://github.com/kr0nsch/perenos-ios/issues/new?template=compatibility_report.yml) · [Contributing guide](CONTRIBUTING.md) · [Changelog](CHANGELOG.md) · [Русский](README.md)

Developed by [kr0nsch](https://github.com/kr0nsch). Built with [.NET 10](https://dotnet.microsoft.com/), [Avalonia](https://avaloniaui.net/), [Netimobiledevice](https://github.com/artehe/Netimobiledevice) and [ipatool](https://github.com/majd/ipatool). Licenses: [MIT](LICENSE) and [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

An independent project, not affiliated with Apple Inc. iPhone and App Store are trademarks of Apple Inc. Use it only with apps you have the right to use.