#!/usr/bin/env bash
# SPDX-License-Identifier: BSD-2-Clause
#
# Cross-compile SDL3, FNA3D, and FAudio for android-arm64 using the Android NDK.
#
# Requirements:
#   - Android NDK r27+ (set ANDROID_NDK_ROOT or rely on default path)
#   - CMake 3.21+
#
# Usage:
#   bash scripts/build-android-native-libs.sh
#
# Output:
#   external/android/arm64-v8a/libSDL3.so
#   external/android/arm64-v8a/libFNA3D.so
#   external/android/arm64-v8a/libFAudio.so

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"

NDK="${ANDROID_NDK_ROOT:-$HOME/Library/Android/sdk/ndk/27.0.12077973}"
ABI="arm64-v8a"
API=26
TOOLCHAIN="$NDK/build/cmake/android.toolchain.cmake"
OUT="$REPO_ROOT/external/android/$ABI"
BUILD_DIR="$REPO_ROOT/build/android"

if [[ ! -f "$TOOLCHAIN" ]]; then
  echo "ERROR: Android NDK toolchain not found at $TOOLCHAIN"
  echo "Set ANDROID_NDK_ROOT to your NDK installation directory."
  exit 1
fi

mkdir -p "$OUT"

echo "==> Building SDL3 for $ABI (API $API)..."
cmake -S "$REPO_ROOT/external/SDL3" \
      -B "$BUILD_DIR/sdl3" \
      -DCMAKE_TOOLCHAIN_FILE="$TOOLCHAIN" \
      -DANDROID_ABI="$ABI" \
      -DANDROID_PLATFORM="android-$API" \
      -DSDL_SHARED=ON \
      -DSDL_STATIC=OFF \
      -DCMAKE_BUILD_TYPE=Release \
      -DSDL_TEST_LIBRARY=OFF \
      -DSDL_TESTS=OFF
cmake --build "$BUILD_DIR/sdl3" --config Release -j"$(nproc 2>/dev/null || sysctl -n hw.logicalcpu)"
cp "$BUILD_DIR/sdl3/libSDL3.so" "$OUT/"
echo "    -> $OUT/libSDL3.so"

SDL3_CMAKE_DIR="$BUILD_DIR/sdl3"

echo "==> Building FNA3D for $ABI (API $API)..."
cmake -S "$REPO_ROOT/external/FNA/lib/FNA3D" \
      -B "$BUILD_DIR/fna3d" \
      -DCMAKE_TOOLCHAIN_FILE="$TOOLCHAIN" \
      -DANDROID_ABI="$ABI" \
      -DANDROID_PLATFORM="android-$API" \
      -DSDL3_DIR="$SDL3_CMAKE_DIR" \
      -DCMAKE_BUILD_TYPE=Release
cmake --build "$BUILD_DIR/fna3d" --config Release -j"$(nproc 2>/dev/null || sysctl -n hw.logicalcpu)"
find "$BUILD_DIR/fna3d" -name "libFNA3D.so" -exec cp {} "$OUT/" \;
echo "    -> $OUT/libFNA3D.so"

echo "==> Building FAudio for $ABI (API $API)..."
cmake -S "$REPO_ROOT/external/FNA/lib/FAudio" \
      -B "$BUILD_DIR/faudio" \
      -DCMAKE_TOOLCHAIN_FILE="$TOOLCHAIN" \
      -DANDROID_ABI="$ABI" \
      -DANDROID_PLATFORM="android-$API" \
      -DSDL3_DIR="$SDL3_CMAKE_DIR" \
      -DCMAKE_BUILD_TYPE=Release \
      -DBUILD_SHARED_LIBS=ON
cmake --build "$BUILD_DIR/faudio" --config Release -j"$(nproc 2>/dev/null || sysctl -n hw.logicalcpu)"
find "$BUILD_DIR/faudio" -name "libFAudio.so" -exec cp {} "$OUT/" \;
echo "    -> $OUT/libFAudio.so"

echo "==> Building SDL3 Java glue JAR..."
SDL_JAVA_DIR="$REPO_ROOT/external/SDL3/android-project/app/src/main/java"
ANDROID_JAR="${ANDROID_HOME:-$HOME/Library/Android/sdk}/platforms/android-36/android.jar"
if [[ ! -f "$ANDROID_JAR" ]]; then
  ANDROID_JAR="${ANDROID_HOME:-$HOME/Library/Android/sdk}/platforms/android-36.1/android.jar"
fi
if [[ ! -f "$ANDROID_JAR" ]]; then
  echo "WARNING: android.jar not found; skipping Java JAR build."
else
  CLASSES_TMP="$(mktemp -d)"
  trap "rm -rf $CLASSES_TMP" EXIT
  javac -source 8 -target 8 -Xlint:-options \
    -classpath "$ANDROID_JAR" \
    -d "$CLASSES_TMP" \
    "$SDL_JAVA_DIR/org/libsdl/app/"*.java
  jar cf "$OUT/../sdl3-java.jar" -C "$CLASSES_TMP" .
  echo "    -> $OUT/../sdl3-java.jar"
fi

echo ""
echo "Done. Native libraries:"
ls -lh "$OUT/"
