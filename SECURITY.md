# Security policy

## Supported versions

Only the latest release receives fixes.

## Reporting a vulnerability

Please report security problems privately through
[GitHub security advisories](https://github.com/kr0nsch/perenos-ios/security/advisories/new)
rather than in a public issue. Include the Perenos version, what you found and how to
reproduce it. You should get a reply within a week.

## How Perenos handles secrets

- The original 1.12.0 release can expose the password, verification code or session
  passphrase to local process inspection through ipatool command-line arguments.
  Since 1.12.0 build 1, the bundled engine reads one size-limited request from redirected
  standard input. The command line contains only `--perenos-stdin`. There is no
  fallback to secrets in arguments. Upgrade the application and its engine together.
  Perenos does not persist the Apple Account password. Use a trusted computer.
- ipatool's session file is encrypted with a random passphrase. On Windows it is protected
  with current-user DPAPI in `%LOCALAPPDATA%\Perenos\ipatool\keychain.key` (or portable
  `Data`). On macOS the passphrase is stored in the current user's login Keychain as
  `Perenos.ipatool.session` with a user-level ACL (`security -A`), the analogue of DPAPI
  CurrentUser: same-user processes read it without per-application prompts, and ad-hoc
  re-signed updates keep working. The passphrase travels as a short-lived argument of the
  Apple-signed `security` tool and can briefly appear in the process list to other local
  users; the exposure window is short and the item is ACL-protected at rest.
- On macOS and Linux the encrypted ipatool session itself lives in a file keyring inside the
  ipatool state directory (pinned engine patches `build/patches/ipatool-macos-file-keyring.patch`
  and `build/patches/ipatool-linux-file-keyring.patch`), not in the system keychain: on macOS
  system-keychain ACLs break ad-hoc re-signed updates (`OSStatus -60006`), and on Linux a file
  keyring keeps multi-account isolation independent of D-Bus Secret Service availability.
- On Linux, the random passphrase encrypting that session file is stored via the freedesktop
  Secret Service (`secret-tool`) when an unlocked user keyring is available, falling back to a
  mode-`0600` key file (`keychain.key`) inside a mode-`0700` directory under
  `~/.local/share/Perenos/ipatool` (or portable `Data`) on headless or minimal desktops.
- Diagnostic logs never intentionally contain passwords, verification codes or passphrases;
  device identifiers are shortened. Review any log before sharing it.
- New download journals use a SHA-256 digest of the normalized account identifier
  to keep interrupted transfers separate. This digest is pseudonymous and can be
  guessed from a known email. Treat journals, logs and IPA metadata as private.
  Older journals lack this identifier. Check the purchasing account before resuming.
- The bundled ipatool binary is built from an upstream snapshot pinned by full commit and
  SHA-256 (`build/ipatool.json`) with a fixed Go toolchain. Local patches listed in the same
  manifest are checksum-verified and applied before building. macOS and Linux require native CGO.
- [Release 1.12.0](https://github.com/kr0nsch/perenos-ios/releases/tag/v1.12.0) includes a manual update for Windows, Linux and macOS.
  [SHA256SUMS-build.6-all.txt](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/SHA256SUMS-build.6-all.txt)
  covers all eight build 6 packages from [commit `5f7c3e1`](https://github.com/kr0nsch/perenos-ios/tree/5f7c3e195e9a5f36b3f4ee002e08834cedd31b6d).
  The four Linux packages and two macOS test DMGs have Sigstore attestations from
  [GitHub Actions](https://github.com/kr0nsch/perenos-ios/actions/runs/52261002364). Verify a downloaded package with
  `gh attestation verify Perenos-1.12.0-build.6-linux-x64.deb -R kr0nsch/perenos-ios`,
  substituting its filename. The two Windows build 6 packages were built locally without
  Authenticode or a Sigstore attestation. [SHA256SUMS-build.6.txt](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/SHA256SUMS-build.6.txt)
  remains available for those two files.
- [SHA256SUMS.txt](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/SHA256SUMS.txt)
  covers the six original 1.12.0 packages. The original Windows and macOS files have
  Sigstore attestations. The tag and automatic source archives refer to that original release.
- The built-in updater uses HTTPS and checks packages against the release's
  `SHA256SUMS.txt`. A mismatch aborts the update. These checks cover integrity and
  rely on the same release account for both files. They cannot establish an independent
  publisher identity. Automatic installation waits for an idle start screen and can be
  disabled in Settings. It looks for a newer public version, so switching from the
  original release to another 1.12.0 build is manual.
- Windows Authenticode signing turns on when `WINDOWS_SIGNING_CERT` (base64 .pfx) and
  `WINDOWS_SIGNING_CERT_PASSWORD` are configured. Provenance is not an Authenticode
  publisher signature.
- Stable macOS packages require a Developer ID Application certificate and Apple
  notarization. The temporary CI keychain is not uploaded as an artifact. Ad-hoc packages
  from CI are for development checks only, not a substitute for notarized releases.

Portable Windows and Linux builds use `Data` next to the executable and save IPAs
in `Data/Downloads` by default. Keep the entire folder private: in addition to
packages and logs, `settings.json` can contain account email addresses and local paths.

For non-portable builds, Windows stores application data in `%LOCALAPPDATA%\Perenos`; macOS uses
`~/Library/Application Support/Perenos`; Linux uses `$XDG_DATA_HOME/Perenos` (typically
`~/.local/share/Perenos`). The default saved-app folder is `Downloads/Perenos` (respecting
`XDG_DOWNLOAD_DIR` from `$XDG_CONFIG_HOME/user-dirs.dirs`, normally `~/.config/user-dirs.dirs`, on Linux). Existing Windows settings, sessions,
pair records and saved apps migrate automatically from earlier versions without overwriting newer
files or moving custom download folders. The old DPAPI encryption contract is preserved.
