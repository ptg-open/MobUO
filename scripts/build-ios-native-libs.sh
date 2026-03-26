#!/bin/bash
# Build native libraries (SDL3, FNA3D, FAudio) for iOS targets.
# Only needed when updating library versions or applying new patches.
# Normal developers do not need to run this — prebuilt libs are checked in.
#
# Usage:
#   bash scripts/build-ios-native-libs.sh [--target sim|device|all]
#
# Targets:
#   sim    (default) — iossimulator-arm64, output: external/iossimulator/
#   device           — ios-arm64,          output: external/ios/
#   all              — both of the above
#
# Requires: cmake 3.16+, Xcode with iOS SDK

set -e

REPO_ROOT="$(cd "$(dirname "$0")/.." && pwd)"
SDL3_SRC="$REPO_ROOT/external/SDL3"
FNA3D_SRC="$REPO_ROOT/external/FNA/lib/FNA3D"
FAUDIO_SRC="$REPO_ROOT/external/FNA/lib/FAudio"
BUILD_DIR_PREFIX="$(basename $(pwd))"
BUILD_DIR="/tmp/${BUILD_DIR_PREFIX}-ios-native-build"

# Parse --target flag (default: sim)
BUILD_TARGET="sim"
while [[ $# -gt 0 ]]; do
  case $1 in
    --target) BUILD_TARGET="$2"; shift 2 ;;
    *) shift ;;
  esac
done

if [[ "$BUILD_TARGET" != "sim" && "$BUILD_TARGET" != "device" && "$BUILD_TARGET" != "all" ]]; then
  echo "ERROR: --target must be sim, device, or all"
  exit 1
fi

mkdir -p "$BUILD_DIR"

# Ensure submodules are initialised
echo "==> Updating submodules..."
git -C "$REPO_ROOT" submodule update --init --recursive external/SDL3 external/FNA

# ── SDL3 Metal patch ─────────────────────────────────────────────────────────
# The iOS Simulator's software Metal GPU does not support setDepthClipMode:.
# The patch guards that call with #if !TARGET_OS_SIMULATOR (idempotent).
# The guard is a no-op for real device builds (TARGET_OS_SIMULATOR is false).

METAL_FILE="$SDL3_SRC/src/gpu/metal/SDL_gpu_metal.m"

# Patch 1: guard setDepthClipMode: — not supported by the simulator's virtual GPU.
if grep -qE "setDepthClipMode.*TARGET_OS_SIMULATOR|TARGET_OS_SIMULATOR.*setDepthClipMode" "$METAL_FILE"; then
    echo "==> SDL3 patch 1 (setDepthClipMode) already applied."
else
    echo "==> Patching SDL3: guarding setDepthClipMode: for iOS Simulator..."
    sed -i.bak \
        's/\(\[metalCommandBuffer->renderEncoder setDepthClipMode:SDLToMetal_DepthClipMode(pipeline->rasterizerState\.enable_depth_clip)\]\);/#if !TARGET_OS_SIMULATOR\n        \1;\n#endif/' \
        "$METAL_FILE"
fi

# Patch 2: hardware requirements check — skip GPU family query on simulator.
# In the iOS Simulator the Metal device is in "iOS mode"; supportsFamily: always returns NO
# for both MTLGPUFamilyApple3 and MTLGPUFamilyMac2. A modern Mac always meets requirements.
if grep -q "hasHardwareSupport = true;.*TARGET_OS_SIMULATOR\|TARGET_OS_SIMULATOR" "$METAL_FILE" && grep -q "hasHardwareSupport = true;" "$METAL_FILE"; then
    echo "==> SDL3 patch 2 (hardware requirements) already applied."
else
    echo "==> Patching SDL3: bypassing GPU family check for iOS Simulator..."
    python3 - "$METAL_FILE" <<'PYEOF'
import sys
path = sys.argv[1]
src = open(path).read()
old = (
    "        if (@available(iOS 13.0, tvOS 13.0, *)) {\n"
    "            hasHardwareSupport = [device supportsFamily:MTLGPUFamilyApple3];\n"
    "        }"
)
new = (
    "#if TARGET_OS_SIMULATOR\n"
    "        // The iOS Simulator runs on the host Mac GPU. The Metal device is presented in\n"
    "        // iOS mode so GPU family queries (Apple3, Mac2) always return NO. A modern Mac\n"
    "        // running the simulator always exceeds SDL_GPU Metal requirements.\n"
    "        hasHardwareSupport = true;\n"
    "#else\n"
    "        if (@available(iOS 13.0, tvOS 13.0, *)) {\n"
    "            hasHardwareSupport = [device supportsFamily:MTLGPUFamilyApple3];\n"
    "        }\n"
    "#endif"
)
if old not in src:
    print("WARNING: SDL3 patch 2 target not found — skipping")
    sys.exit(0)
open(path, 'w').write(src.replace(old, new, 1))
print("    -> patched")
PYEOF
fi

# ── build_libs <sysroot> <suffix> <out_dir> ──────────────────────────────────

build_libs() {
    local SYSROOT="$1"
    local SUFFIX="$2"
    local OUT_DIR="$3"

    mkdir -p "$OUT_DIR"

    # SDL3
    local SDL3_BUILD="$BUILD_DIR/build-sdl3-$SUFFIX"
    echo "==> Configuring SDL3 for $SYSROOT (in ${SDL3_BUILD})..."
    cmake -S "$SDL3_SRC" -B "$SDL3_BUILD" \
        -DCMAKE_SYSTEM_NAME=iOS \
        -DCMAKE_OSX_ARCHITECTURES=arm64 \
        -DCMAKE_OSX_SYSROOT="$SYSROOT" \
        -DCMAKE_OSX_DEPLOYMENT_TARGET=16.0 \
        -DSDL_SHARED=ON \
        -DSDL_STATIC=OFF \
        -DSDL_TEST_LIBRARY=OFF \
        -DSDL_TESTS=OFF \
        -DCMAKE_BUILD_TYPE=Release

    echo "==> Building SDL3 ($SYSROOT)..."
    cmake --build "$SDL3_BUILD" --config Release
    cp "$SDL3_BUILD/libSDL3.dylib" "$OUT_DIR/libSDL3.dylib"
    echo "    -> $OUT_DIR/libSDL3.dylib"

    # FNA3D
    local FNA3D_BUILD="$BUILD_DIR/build-fna3d-$SUFFIX"
    echo "==> Configuring FNA3D for $SYSROOT..."
    cmake -S "$FNA3D_SRC" -B "$FNA3D_BUILD" \
        -DCMAKE_SYSTEM_NAME=iOS \
        -DCMAKE_OSX_ARCHITECTURES=arm64 \
        -DCMAKE_OSX_SYSROOT="$SYSROOT" \
        -DCMAKE_OSX_DEPLOYMENT_TARGET=16.0 \
        -DBUILD_SHARED_LIBS=ON \
        -DSDL3_DIR="$SDL3_BUILD" \
        -DCMAKE_BUILD_TYPE=Release

    echo "==> Building FNA3D ($SYSROOT)..."
    cmake --build "$FNA3D_BUILD" --config Release
    cp "$FNA3D_BUILD/libFNA3D.dylib" "$OUT_DIR/libFNA3D.dylib"
    echo "    -> $OUT_DIR/libFNA3D.dylib"

    # FAudio
    local FAUDIO_BUILD="$BUILD_DIR/build-faudio-$SUFFIX"
    echo "==> Configuring FAudio for $SYSROOT..."
    cmake -S "$FAUDIO_SRC" -B "$FAUDIO_BUILD" \
        -DCMAKE_SYSTEM_NAME=iOS \
        -DCMAKE_OSX_ARCHITECTURES=arm64 \
        -DCMAKE_OSX_SYSROOT="$SYSROOT" \
        -DCMAKE_OSX_DEPLOYMENT_TARGET=16.0 \
        -DBUILD_SHARED_LIBS=ON \
        -DSDL3_DIR="$SDL3_BUILD" \
        -DCMAKE_BUILD_TYPE=Release

    echo "==> Building FAudio ($SYSROOT)..."
    cmake --build "$FAUDIO_BUILD" --config Release
    cp "$FAUDIO_BUILD/libFAudio.dylib" "$OUT_DIR/libFAudio.dylib"
    echo "    -> $OUT_DIR/libFAudio.dylib"

    # ── Fix device-only rpath issues ──────────────────────────────────────────
    # CMake bakes the SDL3 build-directory path (/tmp/…) into FNA3D and FAudio's
    # LC_RPATH, and records the dependency as @rpath/libSDL3.0.dylib (versioned).
    # On a physical device dyld cannot resolve that path and the versioned name
    # doesn't match the bundled filename (libSDL3.dylib).  Fix both issues so the
    # copied libs are self-contained and ready for the app bundle.
    if [[ "$SUFFIX" == "ios" || "$SUFFIX" == "iossim" ]]; then
        for LIB in "$OUT_DIR/libFNA3D.dylib" "$OUT_DIR/libFAudio.dylib"; do
            install_name_tool -change "@rpath/libSDL3.0.dylib" "@executable_path/libSDL3.dylib" "$LIB"
            install_name_tool -delete_rpath "$SDL3_BUILD" "$LIB" 2>/dev/null || true
        done
        echo "    -> fixed SDL3 rpath in device dylibs"
    fi

    echo ""
    echo "==> Libraries for $SYSROOT written to $OUT_DIR"
}

# ── Dispatch ─────────────────────────────────────────────────────────────────

[[ "$BUILD_TARGET" == "sim" || "$BUILD_TARGET" == "all" ]] && \
    build_libs iphonesimulator iossim "$REPO_ROOT/external/iossimulator"

[[ "$BUILD_TARGET" == "device" || "$BUILD_TARGET" == "all" ]] && \
    build_libs iphoneos ios "$REPO_ROOT/external/ios"

echo "Done."
if [[ "$BUILD_TARGET" == "sim" || "$BUILD_TARGET" == "all" ]]; then
    echo "Simulator libs → run: bash scripts/build-ios-sim.sh"
fi
if [[ "$BUILD_TARGET" == "device" || "$BUILD_TARGET" == "all" ]]; then
    echo "Device libs    → run: bash scripts/build-ios-device.sh --deploy"
fi
