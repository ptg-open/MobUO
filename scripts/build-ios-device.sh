#!/bin/bash
# Build ClassicUO for a physical iOS device, optionally deploy.
#
# Usage:
#   bash scripts/build-ios-device.sh [--deploy] [--attach] [--device <name|udid>] [--no-codesign]
#
# Options:
#   --deploy              Install to a connected device after building
#   --attach              Deploy then launch the app and stream its console output (implies --deploy)
#   --device <name|udid>  Target device name or UDID (default: auto = first connected)
#                         Run: xcrun devicectl list devices
#   --no-codesign         Skip code signing (useful with free Apple ID accounts).
#                         Produces an unsigned .app suitable for manual signing via
#                         Xcode (Devices & Simulators window) or re-signing later.
#
# Requires:
#   APPLE_TEAM_ID env var  (e.g. export APPLE_TEAM_ID=XXXXXXXXXX)
#                          Not required when using --no-codesign
#   Device native libs     (run: bash scripts/build-ios-native-libs.sh --target device)
#   Xcode 15+ with a connected device (for --deploy)

set -e

REPO_ROOT="$(cd "$(dirname "$0")/.." && pwd)"
LIBS_DIR="$REPO_ROOT/external/ios"
PROJ="$REPO_ROOT/src/ClassicUO.iOS/ClassicUO.iOS.csproj"
APP="$REPO_ROOT/src/ClassicUO.iOS/bin/Debug/net10.0-ios/ios-arm64/ClassicUO.iOS.app"
DEPLOY=0
ATTACH=0
NO_CODESIGN=0
DEVICE="auto"

while [[ $# -gt 0 ]]; do
  case $1 in
    --deploy)      DEPLOY=1;         shift ;;
    --attach)      ATTACH=1; DEPLOY=1; shift ;;
    --no-codesign) NO_CODESIGN=1;    shift ;;
    --device)      DEVICE="$2";      shift 2 ;;
    *) shift ;;
  esac
done

# Guard: native device libs
for lib in libSDL3.dylib libFNA3D.dylib libFAudio.dylib; do
  if [ ! -f "$LIBS_DIR/$lib" ]; then
    echo "ERROR: $LIBS_DIR/$lib not found."
    echo "Run: bash scripts/build-ios-native-libs.sh --target device"
    exit 1
  fi
done

# Guard: team ID (not required when skipping codesign)
if [ $NO_CODESIGN -eq 0 ] && [ -z "${APPLE_TEAM_ID:-}" ]; then
  echo "ERROR: APPLE_TEAM_ID env var is not set."
  echo "Find your Team ID at https://developer.apple.com/account → Membership"
  echo "Then run: export APPLE_TEAM_ID=XXXXXXXXXX"
  echo ""
  echo "Alternatively, build without signing: bash scripts/build-ios-device.sh --no-codesign"
  exit 1
fi

if [ $NO_CODESIGN -eq 1 ]; then
  echo "==> Building ClassicUO.iOS (ios-arm64, Debug, unsigned)..."
  dotnet build "$PROJ" \
    -f net10.0-ios \
    -r ios-arm64 \
    -c Debug \
    /p:EnableCodeSigning=false \
    /p:CodesignEntitlements= \
    /p:CodesignKey= \
    /p:AppleDeveloperId=
else
  echo "==> Building ClassicUO.iOS (ios-arm64, Debug, team=$APPLE_TEAM_ID)..."
  dotnet build "$PROJ" \
    -f net10.0-ios \
    -r ios-arm64 \
    -c Debug \
    /p:AppleDeveloperId="$APPLE_TEAM_ID" \
    /p:AutomaticProvisioning=true
fi

if [ $DEPLOY -eq 1 ]; then
  if [ $NO_CODESIGN -eq 1 ]; then
    echo ""
    echo "NOTE: --deploy requires a signed build. To install this unsigned .app:"
    echo "  1. Open Xcode → Window → Devices and Simulators"
    echo "  2. Select your device → click '+' under Installed Apps"
    echo "  3. Choose: $APP"
    exit 1
  fi
  echo "==> Deploying to device ($DEVICE)..."
  xcrun devicectl device install app --device "$DEVICE" "$APP" || {
    echo ""
    echo "Deployment failed. Connected devices:"
    xcrun devicectl list devices 2>/dev/null || true
    echo ""
    echo "Retry with: bash scripts/build-ios-device.sh --deploy --device <name|udid>"
    exit 1
  }
  echo "Done. Launch the app from the device home screen."
  echo "First launch: Settings → General → VPN & Device Management → [your Apple ID] → Trust"
  if [ $ATTACH -eq 1 ]; then
    BUNDLE_ID="eu.classicuo.ios"
    echo ""
    echo "==> Launching $BUNDLE_ID on device ($DEVICE) — streaming output (Ctrl+C to stop)..."
    xcrun devicectl device process launch --console --device "$DEVICE" "$BUNDLE_ID"
  fi
else
  echo ""
  echo "Build complete: $APP"
  if [ $NO_CODESIGN -eq 1 ]; then
    echo ""
    echo "To install (unsigned — Xcode required):"
    echo "  Xcode → Window → Devices and Simulators → [your device] → '+' → select the .app above"
  else
    echo "To deploy:      bash scripts/build-ios-device.sh --deploy"
  fi
fi
