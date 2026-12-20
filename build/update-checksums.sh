#!/usr/bin/env bash
# Replace checksums for rebuilt packages while preserving the other architectures.
set -euo pipefail

manifest="$1"
current="$2"
[[ -s "$current" ]] || { echo "Missing package checksums" >&2; exit 1; }
existing=/dev/null
if [[ -f "$manifest" ]]; then existing="$manifest"; fi
temp="$(mktemp "$manifest.XXXXXX")"
trap 'rm -f "$temp"' EXIT
awk '
  FNR == NR { names[$2] = 1; print; next }
  !($2 in names) { print }
' "$current" "$existing" > "$temp"
chmod 0644 "$temp"
mv -f "$temp" "$manifest"
trap - EXIT
