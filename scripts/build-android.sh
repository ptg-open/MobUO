#!/usr/bin/env bash
# SPDX-License-Identifier: BSD-2-Clause
#
# Build the MobUO Android APK and optionally deploy / attach.
#
# Usage:
#   bash scripts/build-android.sh             # build only
#   bash scripts/build-android.sh --deploy    # build + adb install
#   bash scripts/build-android.sh --attach    # build + install + launch + logcat
#   bash scripts/build-android.sh --deploy --attach   # same as --attach

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
PROJ="$REPO_ROOT/src/ClassicUO.Android/ClassicUO.Android.csproj"
PACKAGE="eu.classicuo.android"
LAUNCHER="${PACKAGE}/.LauncherActivity"

DEPLOY=false
ATTACH=false
for arg in "$@"; do
  case "$arg" in
    --deploy) DEPLOY=true ;;
    --attach) DEPLOY=true; ATTACH=true ;;
  esac
done

echo "==> Restoring packages (android-arm64)..."
dotnet restore "$PROJ" -r android-arm64

echo "==> Building ClassicUO.Android (Release, android-arm64)..."
dotnet build "$PROJ" -c Release -r android-arm64 --no-restore

if $DEPLOY; then
  APK=$(find "$REPO_ROOT/src/ClassicUO.Android/bin/Release/net10.0-android" \
        -name "*-Signed.apk" | head -1)
  # Fall back to unsigned APK
  [[ -z "$APK" ]] && APK=$(find "$REPO_ROOT/src/ClassicUO.Android/bin/Release/net10.0-android" \
        -name "*.apk" | head -1)

  if [[ -z "$APK" ]]; then
    echo "ERROR: No APK found after build."
    exit 1
  fi

  echo "==> Installing $APK via adb..."
  adb install -r "$APK"
fi

if $ATTACH; then
  echo "==> Clearing logcat buffer..."
  adb logcat -c

  echo "==> Launching $LAUNCHER..."
  adb shell am start -n "$LAUNCHER" -W

  # Wait for the process to appear (up to 10 s)
  echo "==> Waiting for process..."
  PID=""
  for i in $(seq 1 20); do
    PID=$(adb shell "pidof -s $PACKAGE 2>/dev/null || true")
    PID="${PID//[$'\r\n']/}"   # strip CR/LF
    [[ -n "$PID" ]] && break
    sleep 0.5
  done

  if [[ -z "$PID" ]]; then
    echo "==> Process never appeared — assuming crash. Crash log:"
    adb logcat -b crash -d -v time
  else
    echo "==> Attached to PID $PID (Ctrl-C to stop):"
    # Show all priorities; --pid filters to just this process
    adb logcat --pid="$PID" -v time "*:V"
  fi
fi
