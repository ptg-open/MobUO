#!/bin/bash
# Build ClassicUO for the iOS Simulator, then install and launch on the booted device.
#
# Usage: bash scripts/build-ios-sim.sh [--attach]
#
# Options:
#   --attach   Launch the app and stream its console output to the terminal (Ctrl+C to stop)

set -e

REPO_ROOT="$(cd "$(dirname "$0")/.." && pwd)"
LIBS_DIR="$REPO_ROOT/external/iossimulator"
PROJ="$REPO_ROOT/src/ClassicUO.iOS/ClassicUO.iOS.csproj"
APP="$REPO_ROOT/src/ClassicUO.iOS/bin/Debug/net10.0-ios/iossimulator-arm64/ClassicUO.iOS.app"
BUNDLE_ID="eu.classicuo.ios"
ATTACH=0

while [[ $# -gt 0 ]]; do
  case $1 in
    --attach) ATTACH=1; shift ;;
    *) shift ;;
  esac
done

# Verify native libraries are present
missing=0
for lib in libSDL3.dylib libFNA3D.dylib libFAudio.dylib; do
    if [ ! -f "$LIBS_DIR/$lib" ]; then
        echo "ERROR: missing $LIBS_DIR/$lib"
        missing=1
    fi
done
if [ $missing -ne 0 ]; then
    echo ""
    echo "Native libraries are missing. Run this first:"
    echo "  bash scripts/build-ios-native-libs.sh"
    exit 1
fi

# Verify a simulator is booted
if ! xcrun simctl list devices booted 2>/dev/null | grep -q "(Booted)"; then
    echo "No booted iOS simulator found."
    echo "Boot one with:  xcrun simctl boot \"iPad Pro 13-inch (M4)\""
    echo "Then open Simulator.app:  open -a Simulator"
    exit 1
fi

echo "==> Building ClassicUO.iOS (iossimulator-arm64, Debug)..."
dotnet build "$PROJ" \
    -f net10.0-ios \
    -r iossimulator-arm64 \
    -c Debug \
    -p:CodesignKey="" \
    -p:CodesignProvision="" \
    -p:CodesignRequireProvisioningProfile=false

echo "==> Installing on booted simulator..."
xcrun simctl install booted "$APP"

if [ $ATTACH -eq 1 ]; then
  echo "==> Launching $BUNDLE_ID — streaming output (Ctrl+C to stop)..."
  xcrun simctl launch --console booted "$BUNDLE_ID"
else
  echo "==> Launching $BUNDLE_ID..."
  xcrun simctl launch booted "$BUNDLE_ID"
  echo "Done. Switch to Simulator.app to see the app."
fi
