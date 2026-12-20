#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd -P)"
if [[ "$(uname -s)" != "Linux" ]]; then
  echo "Linux packages must be built on Linux (a GitHub ubuntu-latest runner also works)." >&2
  exit 2
fi
for command in dotnet tar gzip sha256sum dpkg-deb; do
  command -v "$command" >/dev/null || { echo "Missing required command: $command" >&2; exit 2; }
done

VERSION="${1:-$(DOTNET_NOLOGO=1 dotnet msbuild "$ROOT/Directory.Build.props" -nologo -getProperty:Version)}"
if [[ ! "$VERSION" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
  echo "Version must look like 1.2.3" >&2
  exit 2
fi

BUILD_NUMBER="$(DOTNET_NOLOGO=1 dotnet msbuild "$ROOT/Directory.Build.props" -nologo -p:Version="$VERSION" -getProperty:PerenosBuild)"
[[ "$BUILD_NUMBER" =~ ^[0-9]+$ ]] || { echo "Invalid build number" >&2; exit 2; }
DEB_VERSION="$VERSION"
if [[ "$BUILD_NUMBER" != 0 ]]; then DEB_VERSION="$VERSION-$BUILD_NUMBER"; fi

RIDS=("${@:2}")
if [[ ${#RIDS[@]} -eq 0 ]]; then
  case "$(uname -m)" in
    aarch64|arm64) RIDS=(linux-arm64) ;;
    x86_64) RIDS=(linux-x64) ;;
    *) echo "Unsupported Linux architecture: $(uname -m)" >&2; exit 2 ;;
  esac
fi

RELEASE="$ROOT/artifacts/release"
mkdir -p "$RELEASE"

for RID in "${RIDS[@]}"; do
  if [[ "$RID" != "linux-x64" && "$RID" != "linux-arm64" ]]; then
    echo "Unsupported runtime: $RID" >&2
    exit 2
  fi
  ARCH="${RID#linux-}"
  DEB_ARCH="amd64"
  [[ "$ARCH" == "arm64" ]] && DEB_ARCH="arm64"

  # Build ipatool if missing or stale (uses native bash script; reuses prebuilt stamped binary if valid)
  bash "$ROOT/build/get-ipatool.sh" "$RID"

  # Stage build outputs in a native Linux temp dir so file permissions (0755/0644) and symlinks
  # work reliably even when the repo resides on a shared/NTFS filesystem (e.g. VMware HGFS).
  WORK="$(mktemp -d)"
  trap 'rm -rf "$WORK"' EXIT

  PUBLISH="$WORK/publish"
  mkdir -p "$PUBLISH"

  dotnet publish "$ROOT/src/Perenos/Perenos.csproj" -c Release -r "$RID" \
    -p:Version="$VERSION" -p:ContinuousIntegrationBuild=true -p:UseAppHost=true -p:PublishSingleFile=true \
    --self-contained true -o "$PUBLISH"

  # Normalize permissions (e.g. when copied from a shared NTFS/HGFS checkout)
  find "$PUBLISH" -type d -exec chmod 0755 {} +
  find "$PUBLISH" -type f -exec chmod 0644 {} +
  chmod 0755 "$PUBLISH/Perenos" "$PUBLISH/tools/ipatool"
  test -x "$PUBLISH/Perenos"
  test -x "$PUBLISH/tools/ipatool"

  # 1. Portable universal Linux tar.gz (works on Ubuntu, Debian, Fedora, Arch, Mint, etc.)
  PORTABLE_STAGE="$WORK/tar/Perenos"
  mkdir -p "$PORTABLE_STAGE"
  cp -a "$PUBLISH"/. "$PORTABLE_STAGE/"
  cp "$ROOT/assets/logo.png" "$PORTABLE_STAGE/perenos.png"
  chmod 0644 "$PORTABLE_STAGE/perenos.png"
  cat > "$PORTABLE_STAGE/portable.txt" <<'EOF'
This file enables portable mode: settings, logs and downloaded IPAs stay in ./Data.
Remove this file to store data in ~/.local/share/Perenos instead.
EOF
  chmod 0644 "$PORTABLE_STAGE/portable.txt"
  cat > "$PORTABLE_STAGE/install-desktop-entry.sh" <<'EOF'
#!/usr/bin/env bash
set -euo pipefail
DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd -P)"
mkdir -p "$HOME/.local/share/applications" "$HOME/.local/share/icons/hicolor/512x512/apps"
cp "$DIR/perenos.png" "$HOME/.local/share/icons/hicolor/512x512/apps/perenos.png"
cat > "$HOME/.local/share/applications/perenos.desktop" <<DESKTOP
[Desktop Entry]
Type=Application
Name=Перенос
Name[en]=Perenos
Comment=Перенос приложений между iPhone и библиотека IPA
Comment[en]=Transfer iPhone apps and manage your IPA library
Exec="$DIR/Perenos"
Icon=perenos
Terminal=false
Categories=Utility;
StartupWMClass=Perenos
DESKTOP
echo "Desktop launcher installed to $HOME/.local/share/applications/perenos.desktop"
EOF
  chmod 0755 "$PORTABLE_STAGE/Perenos" "$PORTABLE_STAGE/tools/ipatool" "$PORTABLE_STAGE/install-desktop-entry.sh"

  TAR_NAME="Perenos-${VERSION}-linux-${ARCH}.tar.gz"
  TAR_OUT="$RELEASE/$TAR_NAME"
  rm -f "$TAR_OUT"
  tar --owner=0 --group=0 --numeric-owner -C "$WORK/tar" -czf "$TAR_OUT" Perenos

  # 2. Native .deb package for Ubuntu / Debian / Linux Mint
  DEB_ROOT="$WORK/deb"
  mkdir -p \
    "$DEB_ROOT/DEBIAN" \
    "$DEB_ROOT/opt/perenos" \
    "$DEB_ROOT/usr/bin" \
    "$DEB_ROOT/usr/share/applications" \
    "$DEB_ROOT/usr/share/icons/hicolor/512x512/apps"

  cp -a "$PUBLISH"/. "$DEB_ROOT/opt/perenos/"
  chmod 0755 "$DEB_ROOT/opt/perenos/Perenos" "$DEB_ROOT/opt/perenos/tools/ipatool"
  ln -s "/opt/perenos/Perenos" "$DEB_ROOT/usr/bin/perenos"
  cp "$ROOT/assets/logo.png" "$DEB_ROOT/usr/share/icons/hicolor/512x512/apps/perenos.png"
  chmod 0644 "$DEB_ROOT/usr/share/icons/hicolor/512x512/apps/perenos.png"

  cat > "$DEB_ROOT/usr/share/applications/perenos.desktop" <<'EOF'
[Desktop Entry]
Type=Application
Name=Перенос
Name[en]=Perenos
Comment=Перенос приложений между iPhone и библиотека IPA
Comment[en]=Transfer iPhone apps and manage your IPA library
Exec=/usr/bin/perenos
Icon=perenos
Terminal=false
Categories=Utility;
StartupWMClass=Perenos
EOF
  chmod 0644 "$DEB_ROOT/usr/share/applications/perenos.desktop"

  INSTALLED_KB="$(du -sk "$DEB_ROOT/opt" "$DEB_ROOT/usr" | awk '{sum += $1} END {print sum}')"
  cat > "$DEB_ROOT/DEBIAN/control" <<EOF
Package: perenos
Version: ${DEB_VERSION}
Section: utils
Priority: optional
Architecture: ${DEB_ARCH}
Installed-Size: ${INSTALLED_KB}
Maintainer: kr0nsch <321002847+kr0nsch@users.noreply.github.com>
Homepage: https://kr0nsch.github.io/perenos-ios/
Depends: libc6, libfontconfig1, libx11-6
Recommends: usbmuxd, libimobiledevice-utils, libsecret-tools
Description: Transfer iPhone apps and restore App Store purchases
 Perenos transfers App Store apps between iPhones over USB, restores your own
 purchases unavailable in the Russian App Store, and keeps a local IPA library.
 Free and open source, without jailbreak.
EOF
  chmod 0644 "$DEB_ROOT/DEBIAN/control"

  DEB_NAME="Perenos-${VERSION}-linux-${ARCH}.deb"
  DEB_OUT="$RELEASE/$DEB_NAME"
  rm -f "$DEB_OUT"
  dpkg-deb --root-owner-group --build "$DEB_ROOT" "$DEB_OUT" >/dev/null

  (cd "$RELEASE" && sha256sum "$TAR_NAME" "$DEB_NAME") > "$WORK/checksum.txt"
  bash "$ROOT/build/update-checksums.sh" "$RELEASE/SHA256SUMS.txt" "$WORK/checksum.txt"
  echo "Created $TAR_OUT"
  echo "Created $DEB_OUT"

  rm -rf "$WORK"
  trap - EXIT
done
