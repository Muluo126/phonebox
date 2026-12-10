# Embedded engine for Android 5.1 vendor phones

The `embedded` Android flavor packages Mozilla GeckoView 128.0.20240725162350 (minimum API 21).
It does not load or replace the device's system WebView. It is intended for devices such as the vivo Y51t L
whose firmware selects `com.android.webview` and will not accept Google's differently signed WebView.

## Build

Use JDK 17, Android SDK Platform 35 and Build Tools 35.0.0:

```sh
cd android
./gradlew assembleEmbeddedDebug lintEmbeddedDebug testEmbeddedDebugUnitTest
```

The APK is `app/build/outputs/apk/embedded/debug/app-embedded-debug.apk`.
The embedded build currently packages only ARMv7 native libraries, matching the Y51t L's 32-bit Android userspace.
Its displayed version uses the source version followed by `-gecko128`. The ordinary build uses `assembleSystemDebug` or
`assembleSystemRelease` and has no Gecko dependency. CI checks and uploads both debug variants; releases publish both APKs under distinct names.

The package ID remains `net.oxog.phonebox.deskpanel` so the desktop agent can find the app, provision its USB
certificate pin and read its app-specific USB key. A locally signed APK cannot update an upstream release signed
with a different key. Back up any settings before removing an existing installation; removal clears app pairings
and local panel data. Do not attempt to bypass Android's signature check.

## Integration

`PanelSurface` keeps the existing activity's lifecycle, sensors, pairing dialogs, speech and stream callbacks.
The system flavor wraps WebView; the embedded flavor wraps GeckoView. A loopback-only HTTP adapter serves bundled
assets and forwards requests through the existing `AgentLink`, preserving TLS certificate pinning and device keys.
No computer-side listener, path allow-list or pairing protocol is widened.

Each activity receives a fresh secret. Bundled assets use a secret path; native calls, event polling and agent
requests require a secret header. The adapter sends no CORS permission, validates Host and Origin and rejects
chunked requests. Only the existing read-only image allow-list is available without that header. Proxied documents
retain sandbox protection. Panel documents cannot be framed, the main Gecko session cannot navigate away from the
panel, and referrers are suppressed so external widget pages do not learn the secret asset path.

The page gets the same synchronous `Android` methods through local XMLHttpRequest and receives native events
through authenticated long polling. A stable loopback port preserves Gecko's localStorage origin across restarts.
Embedded upgrades are manual; desktop USB and Wi-Fi updates never substitute a system-engine APK.
System WebView localStorage is not migrated; Android preferences (pairings and keys) are shared within the same app.

## Limits and validation

GeckoView 128 is a pinned legacy engine, not a current browser. Use this compatibility build for the trusted desk
panel; arbitrary external pages and third-party widget content increase its exposure. Updating the engine requires
checking its Android minimum version and testing again. Mozilla's MPL 2.0 notices and library license/source notices
are included with GeckoView; source for this version is available from the matching `-sources.jar` in
https://maven.mozilla.org/maven2/org/mozilla/geckoview/geckoview/128.0.20240725162350/ and the revision in its POM.

Builds and lint/unit checks do not establish device compatibility. Before calling a device supported, verify a
cold launch, page boot, USB live data, native settings controls, pause/resume and app restart on that device.
Custom web pages, phone media, speech, touch controls and every widget type require additional device testing.

Local validation on 2026-12-06: both debug variants assembled; each passed 58 JVM unit tests and lint
(0 errors, 16 warnings). The standalone stream/AgentLink regression checks, bridge/media checks, release metadata
checks and Windows build-staging checks passed. The connected vivo Y51t L reports Android 5.1.1/API 22 and ARMv7.
Both USB install attempts returned `INSTALL_FAILED_CANCELLED_BY_USER`; no embedded-engine launch or live-data test
has completed. The APK was copied to `/sdcard/Download/PhoneBox-0.10.13-gecko128.apk` for manual installation.

## Huawei P9 system-engine drawing compatibility

The system-engine build uses a software layer on Huawei `hi3650` devices on Android API 21–27.
An EVA-AL10 overnight ANR on Android 8 / WebView 138 showed the UI thread blocked in
`ExternalBeginFrameSourceAndroid.doFrame`, with RenderThread and Chrome_InProcGpuThread also waiting.
Software drawing bypasses that WebView GPU path; other hardware, newer Android and the embedded engine keep
normal rendering. The first canvas type is logged as `panel canvas: software; layer=1` for verification.
This trades GPU features and some rendering performance for compatibility on the affected hardware.

The first frame after the change, midnight and 00:15 clock updates, night/page transitions and renderer recovery
are checked separately from long-duration reliability. A short stress run does not prove an overnight hang cured.
The latest native main-thread stall time and stack are kept in the app-private `panel-last-stall.txt`, and logged
on the next start, so a later overnight failure can be investigated after logcat wraps. No pairing keys or page
contents are included. Installing a matching signed APK with `adb install -r` retains app data.
