<p align="center"><img src="assets/logo.png" width="72" alt="Perenos logo"></p>
<h1 align="center">Perenos: restore iPhone apps no longer listed in the App Store</h1>
<p align="center">If an app is no longer listed in the Russian App Store, Perenos can restore it without your old iPhone. You must have downloaded the app with the same Apple Account, and Apple must still offer the download to that account. Perenos can also transfer apps between iPhones and save IPA files.</p>
<p align="center"><b>Windows x64 · Linux x64 and ARM64 · macOS 15+ (test builds)</b><br>Free and open source. No jailbreak required.</p>

<p align="center">
  <a href="https://github.com/kr0nsch/perenos-ios/releases/latest"><b>Download Perenos</b></a> ·
  <a href="https://kr0nsch.github.io/perenos-ios/en/restore/"><b>How to restore apps</b></a> ·
  <a href="https://kr0nsch.github.io/perenos-ios/en/"><b>Project website</b></a> ·
  <a href="https://www.donationalerts.com/r/kr0nsch"><b>Support the project</b></a> ·
  <a href="README.md">Русский</a>
</p>

[Transfer apps to a new iPhone (RU guide)](https://kr0nsch.github.io/perenos-ios/guide/#transfer) · [Save an IPA or install your own](https://kr0nsch.github.io/perenos-ios/en/ipa/)

<p align="center">
  <a href="https://github.com/kr0nsch/perenos-ios/releases/latest"><img src="https://img.shields.io/github/v/release/kr0nsch/perenos-ios?label=Release" alt="Latest release"></a>
  <a href="https://github.com/kr0nsch/perenos-ios/actions/workflows/ci.yml"><img src="https://github.com/kr0nsch/perenos-ios/actions/workflows/ci.yml/badge.svg" alt="Build and tests"></a>
  <img src="https://img.shields.io/badge/Windows%2010%2B%20%C2%B7%20Linux%20%C2%B7%20macOS%2015%2B-Avalonia-7053d9" alt="Windows 10+, Linux, macOS 15+, Avalonia">
  <a href="LICENSE"><img src="https://img.shields.io/badge/MIT-open%20source-27765e" alt="MIT open-source license"></a>
  <a href="https://www.donationalerts.com/r/kr0nsch"><img src="https://img.shields.io/badge/Support-DonationAlerts-1a56ff" alt="Support the project with a voluntary donation"></a>
</p>

<p align="center"><img src="docs/media/build-6/demo-en-light.gif" alt="Perenos: selecting and installing apps on a new iPhone, real app window recording" width="810"></p>
<p align="center"><sub>Perenos 1.12.0 build 6 in demo mode with fictional devices and account. <a href="docs/media/build-6/full-en-light.mp4">Watch the full video</a>.</sub></p>

## Which apps can I restore?

If an app disappears from the Russian App Store, open **Restore apps**. Use **the same Apple Account** that first downloaded it. Even a free app must belong to that account, and Apple must still offer the download.

A service may release several apps under different App Store IDs. Owning an older banking app does not give you a license for its replacement. Reinstalling the old version won’t help if the bank has stopped supporting it.

| Item | Value |
|---|---|
| Purpose | Restore previously downloaded apps no longer listed in the Russian App Store; transfer apps between iPhones; keep an IPA library |
| Platforms | Windows 10 (2004+) and Windows 11 (x64) · Linux x64 and ARM64 (`.deb` and `.tar.gz`) · macOS 15+ test builds for Apple Silicon and Intel |
| Price | Free, no ads or subscriptions |
| License | [MIT](LICENSE), open source |
| Interface languages | Russian and English |
| Current version | [1.12.0](https://github.com/kr0nsch/perenos-ios/releases/tag/v1.12.0) · [build 6 from 28 December 2026](https://github.com/kr0nsch/perenos-ios/blob/5f7c3e195e9a5f36b3f4ee002e08834cedd31b6d/CHANGELOG.md) |
| Developer | [kr0nsch](https://github.com/kr0nsch) |
| Website | [kr0nsch.github.io/perenos-ios](https://kr0nsch.github.io/perenos-ios/en/) |

## Screenshots

Windows x64, version **1.12.0, build 6**. The app ran in demo mode with fictional devices and an example account. [Search the catalog and copy an App Store ID](https://kr0nsch.github.io/perenos-ios/en/#real).

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/build-6/en-dark/apps.png">
    <img src="docs/screenshots/build-6/en-light/apps.png" alt="Apps on the old iPhone with Avito, Alfa-Bank and VK selected." width="760">
  </picture>
</p>

<details>
<summary><b>How to find an app that changed its name</b></summary>

Search for **VK** to find VK and «Вкусняшка». Choose **Only this service** to hide other apps from the same developer. Try **Sber** or **SBOL**, **Alfa-Bank** or **Альфото**, and **Tinkoff** or **T-Bank**.

<p align="center">
  <img src="docs/screenshots/build-6/en-light/search-vk-filter.png" alt="VK and its reissue with the service filter enabled" width="720">
</p>
<p align="center">
  <img src="docs/screenshots/build-6/en-dark/search-sber.png" alt="Sberbank Online reissues in dark mode" width="720">
</p>

</details>

## Download and get started

### 1. Install Perenos

**Already using 1.12.0?** Update manually. Quit Perenos, install the package for your computer and check for **build 6** in **Settings → About**.

| Computer | Download build 6 |
| --- | --- |
| Windows 10 (2004+) and 11 · x64 | [**Installer (.exe)**](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/Perenos-1.12.0-build.6-setup-x64.exe) · [Portable (.zip)](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/Perenos-1.12.0-build.6-portable-x64.zip) |
| Linux · x64 | [Ubuntu / Debian / Mint (.deb)](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/Perenos-1.12.0-build.6-linux-x64.deb) · [Portable (.tar.gz)](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/Perenos-1.12.0-build.6-linux-x64.tar.gz) |
| Linux · ARM64 | [Ubuntu / Debian / Mint (.deb)](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/Perenos-1.12.0-build.6-linux-arm64.deb) · [Portable (.tar.gz)](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/Perenos-1.12.0-build.6-linux-arm64.tar.gz) |
| macOS 15+ · test builds | [Apple Silicon (.dmg)](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/Perenos-1.12.0-build.6-macos-arm64-test.dmg) · [Intel (.dmg)](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/Perenos-1.12.0-build.6-macos-x64-test.dmg) |

[SHA-256 for all eight packages](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/SHA256SUMS-build.6-all.txt) · [Build 6 source](https://github.com/kr0nsch/perenos-ios/tree/5f7c3e195e9a5f36b3f4ee002e08834cedd31b6d) · [All release files](https://github.com/kr0nsch/perenos-ios/releases/tag/v1.12.0)

- **Windows.** Run the installer over your previous installation. Install [Apple Devices](https://apps.microsoft.com/detail/9NP83LWLPZ9K) or iTunes to connect your iPhone.
- **Linux.** Run `uname -m`. Choose x64 for `x86_64` or ARM64 for `aarch64`. Install `usbmuxd` for USB access. On Ubuntu, Debian or Mint, run `sudo apt install ./Perenos-1.12.0-build.6-linux-x64.deb usbmuxd` from your download folder. For ARM64, replace `x64` in the filename with `arm64`.
- **Windows ZIP or Linux tar.gz.** Extract the archive to a new folder. When upgrading, copy your previous `Data` folder next to `Perenos.exe` or `./Perenos`. Keep your original folder until you verify the upgrade.
- **macOS.** Open the DMG and drag Perenos to Applications. Both DMGs are ad-hoc signed test builds without Developer ID or Apple notarization. Gatekeeper may warn about an unidentified developer. First launch on a physical Mac and iPhone operations on macOS remain unverified. [Build from source](#build-from-source).

### 2. Connect your iPhone

Connect the phone over USB, unlock it and tap **Trust**. You can connect the old and new iPhone together or one after the other. On Mac, allow the connection in Finder.

### 3. Choose a task

| Workflow | What it does |
|---|---|
| **New iPhone** | Select apps on the old phone and install only what you need on the new one. |
| **Restore apps** | Find apps removed from the Russian App Store and install the versions Apple offers your account. |
| **Library** | Save original IPAs on your computer and install them later. |

Sign in to your Apple Account on the computer to download apps. During a transfer, **Get free apps you don't own yet** can request a license for a free app that Apple still offers to your account. Restore mode never requests new licenses.

<p align="center"><img src="docs/media/build-6/restore-en-light.gif" alt="Restoring App Store purchases unavailable in Russia with Perenos" width="810"></p>
<p align="center"><sub>Restore in demo mode (1.12.0 build 6). The devices and account are fictional.</sub></p>

## Restore VK Music, Avito and other App Store purchases

1. Open **Restore apps** and sign in to the purchaser's Apple Account on the computer.
2. Wait for the check to finish. The restore list shows only apps unavailable in the Russian App Store.
3. Find the app by name, App Store link, numeric ID or bundle identifier.
4. Select the apps. Choose **Review selection → Install** to install them on the iPhone. To keep the files on your computer, choose **Save IPA**, check the folder and confirm.

A **catalog** badge marks a candidate. Apple checks eligibility at download time. If the purchase history is temporarily unavailable, a dash under **Purchases** means the count is unknown. Search the catalog or press **F5** to retry. History may be incomplete after a region change, and Apple may stop serving an app or a specific version.

The [catalog](https://kr0nsch.github.io/perenos-ios/catalog/russian-app-catalog.json) contains app metadata, not IPAs. GitHub Actions checks the Russian storefront every 30 minutes and when the source list changes. Perenos caches the catalog for up to 24 hours between checks. If a refresh fails, it uses cached or bundled data. Checking purchases and downloading IPAs still require internet access.

[Changes in 1.12.0 and earlier releases](CHANGELOG.md)

## IPA library: save apps and install them later

Choose **Library on this PC → Add apps from an iPhone** to save apps on your computer. Later, choose **Install from your library on iPhone**. In Settings, you can choose a folder and add your own `.ipa` files from trusted sources **with a valid license and signature**.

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

Yes, if Apple still offers those apps to your Apple Account. The restore list shows purchases and catalog candidates unavailable in the Russian App Store. Perenos downloads original packages from Apple's servers, where Apple checks the license.

### Do I need to change my Apple ID region or the account on my iPhone?

No. You sign in to the purchaser's Apple Account only on the computer, inside Perenos. The account, region and settings on your iPhone stay unchanged.

### Do I need a jailbreak to install IPAs?

No. Perenos works with a regular iPhone over USB; it does not hack iOS or bypass FairPlay. IPAs install as ordinary Apple Account purchases, and iOS may ask for the purchaser's account on first launch.

### Can I download an IPA and install it later?

Yes. Library mode saves original IPAs to your computer with metadata, version and iOS compatibility checks. Later, choose **Install from your library on iPhone**. No second sign-in on the computer is required.

### Is Perenos free?

Yes. The source code is available under the [MIT license](LICENSE). There are no ads, subscriptions or hidden telemetry.

### Does Perenos work on macOS?

Only test builds are available for macOS 15+ on Apple Silicon and Intel. They are not notarized by Apple. Operation with a real iPhone on a Mac is unverified.

### Can I pick an older app version?

Choose **Version** on the app row to see up to 30 builds, newest first. The list shows build IDs, plus the version number and minimum iOS when available. Apple may not allow your account to download every listed build.

### What if a download is interrupted or the computer restarts?

Open the library and choose **Resume downloads**. A download with a recorded build ID continues from the saved data. A latest-version request without a build ID starts again because Apple may have changed the build.

### Does Perenos work over Wi-Fi without a cable?

An iPhone with Wi-Fi sync enabled is discovered alongside USB connections. Initial trust and unlocking the device are still required; USB is more reliable for large packages.

### Can I use several Apple Accounts?

Yes. Perenos keeps several Apple Accounts in isolated sessions and lets you switch between them quickly in Settings without leaving the app.

### How is Perenos different from iMazing?

Perenos is a free, open-source program focused on transferring apps between iPhones, restoring purchases removed from the Russian App Store and keeping an IPA library. It does not manage files, photos or device backups.

### I had a website icon on my old iPhone. How do I get it back?

If you added the icon from Safari, it won't appear in your App Store purchases. On your new iPhone, open the official website in Safari and choose Share → Add to Home Screen. [Apple's instructions](https://support.apple.com/en-lamr/guide/iphone/iphea86e5236/ios)

### The app installed, but says this version is no longer supported. What can I do?

Perenos can install an older version, but it can't make the service support it again. If the service has disabled that version, check its official website for the current app or a web version.

## Verify it yourself

| What to verify | Where to look |
|---|---|
| Source code and license | [Repository](https://github.com/kr0nsch/perenos-ios) and [MIT](LICENSE) |
| Tests and builds | [250+ .NET tests and builds for Windows, Linux and macOS](https://github.com/kr0nsch/perenos-ios/actions/workflows/ci.yml) · [Catalog tests and website checks](https://github.com/kr0nsch/perenos-ios/actions/workflows/pages.yml) |
| Package verification for 1.12.0 | [All platforms, build 6](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/SHA256SUMS-build.6-all.txt) · [Earlier packages](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/SHA256SUMS.txt) |
| Screenshots and videos | [How the build 6 screenshots and videos were made](docs/MEDIA.md) |

## Privacy and trust

- No Perenos server, ads, subscription or hidden telemetry.
- The open-source **ipatool**, built from a pinned checksum-verified snapshot, handles sign-in and Apple downloads.
- Perenos does not store your password. Windows uses **DPAPI** to protect the session key. macOS stores it in the login Keychain. Linux uses Secret Service (`secret-tool`) with a mode-`0600` file as a fallback.
- The first sign-in can take several minutes while ipatool prepares Apple's local authentication components.
- The updater checks the package against the release’s `SHA256SUMS.txt`. It opens `.deb` packages and `-test.dmg` test builds for manual installation. You can turn off automatic updates in Settings.
- IPAs can contain the purchaser's email — **do not publish your IPAs**.

For build 6, download [`SHA256SUMS-build.6-all.txt`](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/SHA256SUMS-build.6-all.txt). In your download folder, run the command for your system with your actual filename. Compare the output with the entry for that file. Do not run a file if its checksum differs.

| System | Example SHA-256 command |
| --- | --- |
| Windows, PowerShell | `Get-FileHash .\Perenos-1.12.0-build.6-setup-x64.exe -Algorithm SHA256` |
| Linux | `sha256sum Perenos-1.12.0-build.6-linux-x64.deb` |
| macOS | `shasum -a 256 Perenos-1.12.0-build.6-macos-arm64-test.dmg` |

[GitHub Actions](https://github.com/kr0nsch/perenos-ios/actions/runs/52261002364) issued Sigstore attestations for the four Linux packages and two test DMGs. You can use them to verify build provenance. The two Windows packages were built locally without Authenticode or Sigstore. [How to verify provenance and find checksums for earlier packages](SECURITY.md).

<a id="build-from-source"></a>
<details>
<summary><b>For developers: build, tests and architecture</b></summary>

### Build from source

**For 1.12.0 build 6 on any platform**, use [commit `5f7c3e1`](https://github.com/kr0nsch/perenos-ios/tree/5f7c3e195e9a5f36b3f4ee002e08834cedd31b6d) and its [build instructions](https://github.com/kr0nsch/perenos-ios/blob/5f7c3e195e9a5f36b3f4ee002e08834cedd31b6d/CONTRIBUTING.md). The Windows file version is `1.12.0.6`. Tag `v1.12.0` points to the original release. See the [interface and UX test guide (Russian)](docs/DESIGN.md).

Run the commands from the repository root. All platforms require Git, the **.NET 10 SDK** and **Go 1.26.12**. The build scripts check the exact Go version. Windows also needs PowerShell 7, and Inno Setup 6 for the installer.

```powershell
git clone --branch release/1.12.0-build.6 https://github.com/kr0nsch/perenos-ios.git
cd perenos-ios
./build/Get-Ipatool.ps1
dotnet run --project src/Perenos -- --demo
```

Linux support was added after the `v1.12.0` tag. On Linux x64 and ARM64, install Python 3, `gcc`, `curl`, `tar`, `gzip`, `sha256sum` and `dpkg-deb`. Install `usbmuxd` for iPhone USB access. On ARM64, replace `linux-x64` with `linux-arm64`.

```bash
bash build/get-ipatool.sh linux-x64
dotnet run --project src/Perenos -- --demo
bash build/build-linux.sh
```

On macOS 15+, you also need Xcode Command Line Tools and PowerShell 7. The engine is built with native CGO; macOS ipatool is not built from Windows.

```bash
pwsh build/Get-Ipatool.ps1 -RuntimeIdentifier osx-arm64
dotnet run --project src/Perenos -- --demo
bash build/build-macos.sh
```

For Intel, replace `osx-arm64` with `osx-x64`. Without `MACOS_SIGN_IDENTITY`, the package is ad-hoc signed for development. Set a Developer ID and `MACOS_NOTARY_PROFILE` to enable notarization for public distribution.

### Verification

Since build 1, macOS Keychain tests run under a unique service name. Use a separate macOS user account when testing the original `v1.12.0` tag to protect existing session keys. Website checks require Node.js 24, Python 3.12+ and a browser. [Setup instructions](CONTRIBUTING.md).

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

[![Latest release downloads](https://img.shields.io/github/downloads/kr0nsch/perenos-ios/latest/total?label=Latest%20release%20downloads)](https://github.com/kr0nsch/perenos-ios/releases/latest)
[![Total downloads](https://img.shields.io/github/downloads/kr0nsch/perenos-ios/total?label=Total%20downloads)](https://github.com/kr0nsch/perenos-ios/releases)

### Repository stars

[![Repository stars](https://img.shields.io/github/stars/kr0nsch/perenos-ios?style=social)](https://github.com/kr0nsch/perenos-ios)

[![Star history chart](https://api.star-history.com/svg?repos=kr0nsch/perenos-ios&type=Date)](https://star-history.com/#kr0nsch/perenos-ios&Date)

## Help and contribute

If Perenos helped you, share [the project](https://github.com/kr0nsch/perenos-ios) with someone who could use it, or give it a star on GitHub. Thank you!

Perenos is free. [Donations via DonationAlerts](https://www.donationalerts.com/r/kr0nsch) are optional. The project does not publish donor names or amounts.

[Report a bug](https://github.com/kr0nsch/perenos-ios/issues/new?template=bug_report.yml) · [Report compatibility](https://github.com/kr0nsch/perenos-ios/issues/new?template=compatibility_report.yml) · [Contributing guide](CONTRIBUTING.md) · [Changelog](CHANGELOG.md) · [Русский](README.md)

Developed by [kr0nsch](https://github.com/kr0nsch). Built with [.NET 10](https://dotnet.microsoft.com/), [Avalonia](https://avaloniaui.net/), [Netimobiledevice](https://github.com/artehe/Netimobiledevice) and [ipatool](https://github.com/majd/ipatool). Licenses: [MIT](LICENSE) and [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

An independent project, not affiliated with Apple Inc. iPhone and App Store are trademarks of Apple Inc. Use it only with apps you have the right to use.
