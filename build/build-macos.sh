#!/usr/bin/env bash
#
# build-macos.sh - native arm64 RoTools.app for Apple Silicon.
#
# Usage:  ./build/build-macos.sh
# Output: dist/RoTools.app  and  dist/RoTools-<version>-macos-arm64.zip
#
# Run this on macOS for a locally signed bundle. It also works on Windows or
# Linux (via bash) as a cross-build; the only thing you lose is the ad-hoc
# signature, which macOS will then ask the user to accept on first launch.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
CONFIGURATION="${1:-Release}"
VERSION="$(tr -d '[:space:]' < "$ROOT/version.txt")"
PUBLISH="$ROOT/src/RoTools/bin/$CONFIGURATION/net10.0/osx-arm64/publish"
DIST="$ROOT/dist"

# macOS and CI have "python3"; Git Bash on Windows only has "python", and its
# "python3" is a Store stub that resolves but refuses to run - so actually
# execute each candidate rather than trusting "command -v".
PYTHON=""
for candidate in python3 python; do
  if "$candidate" -c "import sys" >/dev/null 2>&1; then PYTHON="$candidate"; break; fi
done
[[ -n "$PYTHON" ]] || { echo "error: python 3 is required to build the .app bundle" >&2; exit 1; }

echo "Building RoTools $VERSION for osx-arm64..."

dotnet publish "$ROOT/src/RoTools/RoTools.csproj" \
  -c "$CONFIGURATION" \
  -r osx-arm64 \
  --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true \
  -p:DebugType=none

"$PYTHON" "$ROOT/tools/pack_macos_app.py" "$PUBLISH" "$DIST" "$VERSION"

if [[ "$(uname)" == "Darwin" ]]; then
  echo "Ad-hoc signing the bundle..."
  codesign --force --deep --sign - "$DIST/RoTools.app"
  codesign --verify --verbose=2 "$DIST/RoTools.app" || true

  # Re-archive the *signed* bundle. ditto is the only zipper Apple guarantees
  # keeps a signature and its resource forks intact.
  rm -f "$DIST/RoTools-$VERSION-macos-arm64.zip"
  ditto -c -k --sequesterRsrc --keepParent \
    "$DIST/RoTools.app" "$DIST/RoTools-$VERSION-macos-arm64.zip"
fi

cat <<EOF

Done.
  dist/RoTools.app
  dist/RoTools-$VERSION-macos-arm64.zip   (portable + used by the in-app updater)
  dist/RoTools-$VERSION-macos-arm64.dmg   (installer, macOS builds only)

First launch on another Mac:
  xattr -cr /Applications/RoTools.app
  then System Settings > Privacy & Security > Accessibility > enable RoTools
EOF
