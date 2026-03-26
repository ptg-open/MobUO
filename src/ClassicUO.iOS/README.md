# ClassicUO — iOS (Simulator)

> This guide covers both the iOS Simulator and physical device deployment.

---

## Prerequisites

| Tool | Notes |
|------|-------|
| macOS | Required for all iOS tooling |
| Xcode | Installs `xcrun`, the Simulator, and the Metal SDK |
| .NET 10 SDK | [dotnet.microsoft.com](https://dotnet.microsoft.com) |
| .NET iOS workload | `dotnet workload install ios` |

---

## Build & Run

```bash
git clone --recursive https://github.com/ClassicUO/ClassicUO.git
cd ClassicUO
```

Boot an iOS Simulator (iPad Pro recommended for screen space):

```bash
xcrun simctl boot "iPad Pro 13-inch (M4)"
open -a Simulator
```

Build, install, and launch in one step:

```bash
bash scripts/build-ios-sim.sh
```

The script builds the app, installs it on the booted simulator, and launches it automatically.

---

## First launch — setup screen

On first launch a native setup screen appears with two sections:

**UO Server** — the shard to connect to after loading.

| Field | Default | Description |
|-------|---------|-------------|
| Server address | — | Hostname or IP of your UO shard |
| Port | 2593 | Standard UO port |
| Encryption | None | Use **Auto** for shards requiring Twofish/MD5 |

These settings are saved and restored automatically between launches.

**UO Data Files** — enter the base URL of an HTTP server hosting your UO client
files and tap **Download**. The following files are fetched:

- Extensions: `.mul .idx .def .bin .uop .txt`
- Names starting with `Cliloc.` (e.g. `Cliloc.enu`)
- `client.exe`

Files are saved to the app's `Documents/UOData/` folder. Already-present files are skipped.

If you have files pre-placed in `UOData/` (e.g. via Xcode's Devices window or the Files app), tap **Use files already in UOData folder** instead.

---

## Known limitations

- **Landscape only** — rotate the simulator with ⌘← / ⌘→.
- **Simulator performance** — the iOS Simulator uses a software Metal GPU; expect lower frame rates than a real device.

---

## Physical Device Deployment

### Prerequisites

| Requirement | Notes |
|-------------|-------|
| Apple Developer account | Free account works for personal devices (7-day cert) |
| Team ID | Found at https://developer.apple.com/account → Membership |
| Device registered | Xcode → Window → Devices and Simulators → add device |
| Device native libs | Build once (see below) |

### First-time: build device native libraries

```bash
bash scripts/build-ios-native-libs.sh --target device
```

This compiles SDL3, FNA3D, and FAudio for `ios-arm64` (iphoneos sysroot) and writes them to `external/ios/`. Only needed once per library version update.

### Build & Deploy

```bash
export APPLE_TEAM_ID=XXXXXXXXXX   # your 10-char Team ID
bash scripts/build-ios-device.sh --deploy
```

The `--deploy` flag installs to the first connected device (Xcode 15+ required).
Without `--deploy`, the script only builds and prints the `.app` path for manual install.

### Trust the developer certificate

On the device after first install:
**Settings → General → VPN & Device Management → [your Apple ID] → Trust**

---

## Rebuilding native libraries (maintainers only)

The prebuilt simulator libraries (`external/iossimulator/`) are committed to the repository — normal builds do not require this step. Device libraries (`external/ios/`) must be built locally (they are not committed).

```bash
# Simulator only (default)
bash scripts/build-ios-native-libs.sh

# Physical device only
bash scripts/build-ios-native-libs.sh --target device

# Both
bash scripts/build-ios-native-libs.sh --target all
```

SDL3 is included as a git submodule at `external/SDL3` (pinned to `release-3.2.6`). The script initialises submodules automatically and applies the required Metal patch (`setDepthClipMode:` is unsupported on the iOS Simulator's software GPU; the patch is a no-op for real device builds).

Requires: `cmake` 3.16+, Xcode with iOS SDK.
