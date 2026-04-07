# ClassicUO.Android

Android port of ClassicUO (MobUO). Shares networking and configuration logic with iOS via `ClassicUO.Mobile`.

## Prerequisites

| Tool | Version |
|------|---------|
| .NET SDK | 10.0 |
| Android workload | `dotnet workload install android` |
| Android NDK | r27+ (for native libs) |
| CMake | 3.21+ |
| Java SDK | 17+ |
| `adb` | platform-tools |

Set `ANDROID_NDK_ROOT` to your NDK path (default: `~/Library/Android/sdk/ndk/<version>`).

## Build native libraries

Cross-compile SDL3, FNA3D, and FAudio for `android-arm64`:

```bash
bash scripts/build-android-native-libs.sh
```

Outputs: `external/android/arm64-v8a/{libSDL3,libFNA3D,libFAudio}.so`

## Build the APK

```bash
bash scripts/build-android.sh
```

## Build and deploy

```bash
bash scripts/build-android.sh --deploy
```

Requires a connected device or running emulator (`adb devices`).

## Release signing

For a release build, add keystore properties to your environment or pass them as MSBuild properties:

```bash
dotnet publish src/ClassicUO.Android/ClassicUO.Android.csproj \
  -c Release -r android-arm64 \
  -p:AndroidKeyStore=true \
  -p:AndroidSigningKeyStore=/path/to/keystore.jks \
  -p:AndroidSigningKeyAlias=mykey \
  -p:AndroidSigningKeyPass=password \
  -p:AndroidSigningStorePass=password
```

## Architecture

```
ClassicUO.Mobile          ← shared library (net10.0)
  ServerConfiguration.cs  — POCO data model + persistence hooks
  DataDownloader.cs        — HTTP download + UOP validation

ClassicUO.Android         ← this project (net10.0-android)
  MainActivity.cs                     — SDL entry point, runs Client.Run()
  LauncherActivity.cs                 — config list (MAIN/LAUNCHER)
  ConfigurationActivity.cs            — config add/edit + download
  MobUOTheme.cs                       — dark parchment colour helpers
  ServerConfiguration.Persistence.cs  — SharedPreferences implementation
```
