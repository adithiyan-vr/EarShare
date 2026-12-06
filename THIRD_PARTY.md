# Third-Party Dependencies

All third-party libraries used by EarShare are listed below with pinned versions and licenses.

## Windows

| Package | Version | License | Purpose |
|---|---|---|---|
| `NAudio` | `2.2.1` | MIT | WASAPI loopback capture, device enumeration, and shared-mode output |
| `xunit` | `2.9.3` | Apache-2.0 | Unit testing framework |
| `xunit.runner.visualstudio` | `2.8.2` | Apache-2.0 | Visual Studio / `dotnet test` integration |
| `Microsoft.NET.Test.Sdk` | `17.13.0` | MIT | Test host SDK |

Framework packages (`Microsoft.AspNetCore.App`, `Microsoft.WindowsDesktop.App.WPF`) are part of the .NET 10 SDK (MIT License).

## Web Listener

No third-party runtime dependencies or build tools. Plain HTML, CSS, and modern JavaScript using browser Web Audio API and WebSocket.

## Android

| Library | License | Purpose |
|---|---|---|
| AndroidX Core / Lifecycle / Activity Compose | Apache-2.0 | Android Jetpack foundations |
| Jetpack Compose Material 3 & Material Icons Extended | Apache-2.0 | UI toolkit |
| Kotlin Coroutines | Apache-2.0 | Async audio and network operations |
| ZXing Core (`com.google.zxing:core`) | Apache-2.0 | Local QR code decoding for Listen Along join |
| CameraX (`camera-core`, `camera-camera2`, `camera-lifecycle`, `camera-view`) | Apache-2.0 | Camera preview for scanning Listen Along QR codes |
| JUnit 4 / Kotlinx Coroutines Test | EPL-1.0 / Apache-2.0 | Unit tests |
