#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd -P)"
RID="${1:-}"
if [[ -z "$RID" ]]; then
  case "$(uname -m)" in
    aarch64|arm64) RID="linux-arm64" ;;
    x86_64) RID="linux-x64" ;;
    *) echo "Unsupported Linux architecture: $(uname -m)" >&2; exit 2 ;;
  esac
fi

if [[ "$RID" != "linux-x64" && "$RID" != "linux-arm64" ]]; then
  echo "get-ipatool.sh supports linux-x64 and linux-arm64 (got: $RID)." >&2
  exit 2
fi

MANIFEST="$ROOT/build/ipatool.json"
eval "$(python3 - "$MANIFEST" <<'PY'
import json, shlex, sys
m = json.load(open(sys.argv[1], encoding="utf-8"))
print(f"VERSION={shlex.quote(m['version'])}")
print(f"COMMIT={shlex.quote(m['commit'])}")
print(f"GO_VERSION={shlex.quote(m['go_version'])}")
print(f"ARCHIVE_FILE={shlex.quote(m['archive']['file'])}")
print(f"ARCHIVE_URL={shlex.quote(m['archive']['url'])}")
print(f"ARCHIVE_SHA256={shlex.quote(m['archive']['sha256'])}")
patches = m.get("patches", [])
print(f"PATCH_HASHES={shlex.quote(','.join(p['sha256'] for p in patches))}")
print("PATCH_FILES=(" + " ".join(shlex.quote(p["file"]) for p in patches) + ")")
print("PATCH_SHAS=(" + " ".join(shlex.quote(p["sha256"]) for p in patches) + ")")
PY
)"

TARGET_DIR="$ROOT/artifacts/tools/$RID"
TARGET="$TARGET_DIR/ipatool"
STAMP="$TARGET_DIR/ipatool.sha256"
STAMP_VALUE="${ARCHIVE_SHA256};${GO_VERSION};${RID};${PATCH_HASHES}"

for i in "${!PATCH_FILES[@]}"; do
  PATCH_PATH="$ROOT/build/${PATCH_FILES[$i]}"
  if [[ "$(sha256sum "$PATCH_PATH" | awk '{print $1}')" != "${PATCH_SHAS[$i]}" ]]; then
    echo "Checksum mismatch for ${PATCH_FILES[$i]}" >&2
    exit 1
  fi
done

if [[ -f "$TARGET" && -f "$STAMP" && "$(cat "$STAMP")" == "$STAMP_VALUE;$(sha256sum "$TARGET" | awk '{print $1}')" ]]; then
  chmod 0755 "$TARGET" || true
  echo "ipatool $VERSION ($RID) is already present."
  exit 0
fi

for cmd in go curl tar git sha256sum; do
  command -v "$cmd" >/dev/null || { echo "Missing required command: $cmd" >&2; exit 2; }
done

ACTUAL_GO="$(go env GOVERSION)"
if [[ "$ACTUAL_GO" != "go${GO_VERSION}" ]]; then
  echo "Go $GO_VERSION is required, but $ACTUAL_GO was found." >&2
  exit 2
fi

WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

ARCHIVE="$WORK/$ARCHIVE_FILE"
echo "Downloading $ARCHIVE_URL"
curl -fsSL "$ARCHIVE_URL" -o "$ARCHIVE"
ACTUAL_SHA="$(sha256sum "$ARCHIVE" | awk '{print $1}')"
if [[ "$ACTUAL_SHA" != "$ARCHIVE_SHA256" ]]; then
  echo "Checksum mismatch for $ARCHIVE_FILE: expected $ARCHIVE_SHA256, got $ACTUAL_SHA" >&2
  exit 1
fi

EXTRACT="$WORK/x"
mkdir -p "$EXTRACT"
tar -xzf "$ARCHIVE" -C "$EXTRACT"
SOURCE_DIR="$(find "$EXTRACT" -mindepth 1 -maxdepth 2 -name go.mod -printf '%h\n' | head -n 1)"
if [[ -z "$SOURCE_DIR" ]]; then
  echo "No Go module found in $ARCHIVE_FILE." >&2
  exit 1
fi

for i in "${!PATCH_FILES[@]}"; do
  PATCH_PATH="$ROOT/build/${PATCH_FILES[$i]}"
  git -C "$SOURCE_DIR" apply --whitespace=nowarn "$PATCH_PATH"
  echo "Applied ${PATCH_FILES[$i]}"
done

GOARCH="amd64"
CC_BIN="${CC:-}"
if [[ "$RID" == "linux-arm64" ]]; then
  GOARCH="arm64"
  if [[ "$(uname -m)" != "aarch64" && "$(uname -m)" != "arm64" && -z "$CC_BIN" ]]; then
    CC_BIN="aarch64-linux-gnu-gcc"
  fi
fi

BUILT="$WORK/ipatool"
(
  cd "$SOURCE_DIR"
  if [[ -n "$CC_BIN" ]]; then
    export CC="$CC_BIN"
  fi
  GOOS=linux GOARCH="$GOARCH" CGO_ENABLED=1 GOTOOLCHAIN="$ACTUAL_GO" GOWORK=off \
    go build -mod=readonly -trimpath -buildvcs=false \
    -ldflags "-X github.com/majd/ipatool/v2/cmd.version=${VERSION}" \
    -o "$BUILT" .
)

mkdir -p "$TARGET_DIR"
cp "$BUILT" "$TARGET"
chmod 0755 "$TARGET"
printf '%s;%s' "$STAMP_VALUE" "$(sha256sum "$TARGET" | awk '{print $1}')" > "$STAMP"
echo "ipatool $VERSION ($RID) built from $COMMIT and saved to $TARGET"
