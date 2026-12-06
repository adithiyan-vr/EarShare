<div align="center">
  <img src="Designs/earshare-logo.svg" alt="EarShare Logo" width="128" height="128" />

  <h1>EarShare</h1>
  <p><strong>Listen together on one device — each person on their own earphones, in sync.</strong></p>

  <p>
    <img src="https://img.shields.io/badge/Windows-.NET%2010%20%7C%20WPF-512BD4?style=flat-square" alt=".NET 10 WPF" />
    <img src="https://img.shields.io/badge/Audio-WASAPI%20Loopback-06B6D4?style=flat-square" alt="WASAPI Loopback" />
    <img src="https://img.shields.io/badge/Android-Kotlin%20%7C%20Compose-3DDC84?style=flat-square" alt="Android Jetpack Compose" />
    <img src="https://img.shields.io/badge/Listen%20Along-Local%20Wi--Fi%20WebSocket-3B82F6?style=flat-square" alt="Local Wi-Fi WebSocket" />
    <img src="https://img.shields.io/badge/Privacy-Zero%20Cloud%20%7C%20No%20Accounts-10B981?style=flat-square" alt="Zero Cloud" />
  </p>

  <p>
    <a href="#why-earshare">Why EarShare</a> •
    <a href="#applications">Applications</a> •
    <a href="#how-it-works">How It Works</a> •
    <a href="#platform-compatibility">Compatibility</a> •
    <a href="#getting-started">Getting Started</a> •
    <a href="#safety--privacy">Safety &amp; Privacy</a>
  </p>
</div>

---

> **Honesty first:** EarShare never claims zero latency. Every audio path adds some delay—especially Bluetooth. On Windows, EarShare keeps your slowest device as the **Main output** and delays faster wired/USB copies to match it so two people can watch movies or study without distracting echo.

## Why EarShare

Most laptops and phones only play audio to a single pair of earphones at a time. Existing workarounds require proprietary hardware (AirPods/Beats or Bluetooth LE Audio on both headsets), physical 3.5 mm splitters, or complex audio routing tools.

EarShare provides a simple, free multi-earphone experience across three surfaces:
- **Windows Host (`EarShare.App`):** Captures system playback via WASAPI loopback and copies it to **1–3 extra outputs** with per-device volume, mute, delay alignment (`0–500 ms`), automatic clock-drift correction, and a built-in calibration test click.
- **Phone Web Listener (`web-listener/`):** Zero-install browser page hosted on your local Wi-Fi—friends scan a QR code, get host approval, and listen in their phone browser.
- **Android Companion (`android/`):** Checks your phone's real hardware capabilities honestly, provides a native Listen Along QR receiver, and includes an experimental `AudioPlaybackCapture` mode for wired + Bluetooth testing.

---

## Applications

<div align="center">
  <img src="Designs/earshare-surfaces.svg" alt="EarShare Windows, Web Listener, and Android Applications" width="100%" />
</div>

| Surface | Stack | Key Capabilities |
|---|---|---|
| **Windows Desktop** | C#, .NET 10, WPF (MVVM), NAudio 2.2.1, ASP.NET Core Kestrel | Anchor + copy sharing (up to 3 extra outputs), per-output volume/mute, `0–500 ms` delay slider, anchor-only 30 s test click, Sync helper, ±0.5% drift resampling, device disconnect/reconnect recovery, Dark/Light themes, system tray & `Ctrl+Shift+S` shortcut |
| **Web Listener** | Plain HTML, CSS, JavaScript, Web Audio API | Offline-capable local page (`no build step`, `no external scripts`), `▶ Listen` gesture unlock, 30% default volume, 60–120 ms `AudioBufferSourceNode` jitter buffer, connection health indicator |
| **Android App** | Kotlin, Jetpack Compose (Material 3), CameraX, ZXing | Hardware capability inspector (`Works` / `Unknown` / `Not supported`), native RFC 6455 WebSocket PCM receiver with QR scanner, guarded `MediaProjection` + `AudioPlaybackCapture` foreground service |

---

## How It Works

<div align="center">
  <img src="Designs/earshare-architecture.svg" alt="EarShare Anchor and Copy Architecture" width="100%" />
</div>

1. **Anchor & Copy (Windows):** Your slowest headset (usually Bluetooth) stays as the Windows default output (**Main output**). Video players continue compensating lip-sync for it automatically.
2. **Loopback Capture & Fan-Out:** `WasapiCaptureService` captures the shared-mode mix, normalizes it to **48 kHz stereo float**, and distributes blocks via `FanOutBus`—strictly excluding the Main output so feedback loops are impossible.
3. **Delay & Drift Compensation:** Each extra output runs in its own `OutputPipeline` with a lock-free SPSC ring buffer, configurable `0–500 ms` delay line, smooth gain ramping, and `SyncController` adaptive resampling (`±0.5%`) to keep device clocks aligned over long movies.
4. **Listen Along Protocol:** When enabled by the host, `ListenAlongServer` streams 20 ms binary WebSocket frames (`[4B sequence][8B captureTimeUs][3840B 16-bit 48 kHz stereo PCM]`) to up to **3 host-approved** listeners on the same LAN.

---

## Platform Compatibility

> Real-hardware matrix measurements on reference devices are tracked in [TODO.md](Artifacts/TODO.md) (`Phase 0–5`). Untested combinations are never marked as verified.

| Combination | Windows Laptop | Android Phone | iPhone / iPad |
|---|---|---|---|
| **Wired + Classic Bluetooth** | Supported by design (EarShare Windows) | Experimental / device-dependent (`AudioPlaybackCapture`) | Not available to third-party apps |
| **Bluetooth + Bluetooth** | Supported by design (depends on BT adapter bandwidth) | No public API (vendor-specific, e.g. Samsung Dual Audio) | Built-in Apple Audio Sharing (AirPods/Beats) |
| **LE Audio + LE Audio** | Built into Windows 11 on supported hardware | Built into Android 13+ on supported hardware | Not covered |
| **Friend on Phone over Wi-Fi** | Host (`EarShare.App`) | Listener (Browser or Android app) | Listener (Safari / Browser) |

---

## Getting Started

### Option 1: Download Prebuilt Releases
Prebuilt single-file Windows executables (`EarShare.exe`) and Android APKs (`app-debug.apk`) are published via **GitHub Releases** from [`.github/workflows/release.yml`](.github/workflows/release.yml).

### Option 2: Build from Source

#### Windows Desktop App (.NET 10)
```powershell
cd windows
dotnet restore
dotnet build -warnaserror
dotnet test
dotnet run --project EarShare.App
```

Export a standalone single-file `.exe` (output goes to `dist\EarShare.exe`, ignored by Git):
```powershell
cd windows
dotnet publish EarShare.App\EarShare.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o ..\dist
```

#### Android App (JDK 17+ / Android SDK 36)
```powershell
cd android
.\gradlew.bat assembleDebug
.\gradlew.bat testDebugUnitTest
```
Output APK: `android\app\build\outputs\apk\debug\app-debug.apk`.

---

## Repository Layout

```text
EarShare/
├── .github/workflows/     CI build & GitHub Release automation
├── Artifacts/             Product & engineering specs (PRD, ARCHITECTURE, DESIGN, RULES, TODO, AGENTS)
├── Designs/               Vector logo (earshare-logo.svg) & README visual diagrams
├── docs/adr/              Architecture Decision Records (e.g., ADR-006 NAudio 2.2.1)
├── web-listener/          Offline HTML/JS phone listener served by ListenAlongServer
├── windows/
│   ├── EarShare.Core/         Platform-independent DSP, ring buffers, sync, profiles, QR generator
│   ├── EarShare.Audio/        NAudio 2.2.1 WASAPI capture, device watcher, shared-mode sinks
│   ├── EarShare.ListenAlong/  Kestrel HTTP + WebSocket server & 20 ms PCM packetizer
│   ├── EarShare.App/          WPF MVVM UI, dark/light themes, tray icon, Sync helper
│   └── EarShare.Tests/        xUnit test suite (ring buffers, drift sync, session state, QR, framing)
└── android/               Kotlin + Jetpack Compose companion app & unit tests
```

---

## Safety & Privacy

- **Zero audio storage or cloud:** No audio is ever written to disk or sent to the internet; no user accounts or analytics exist.
- **No feedback loops:** Captured audio is strictly blocked from ever routing back to the Main output device; the calibration test click is the only sound played on the Main output.
- **Hearing protection:** New shared outputs and phone listeners always start at **30% volume**, volume changes ramp smoothly to prevent clicks, and reconnected devices never return louder than their saved level.
- **Local Listen Along security:** Off by default, local-network only, protected by a fresh random per-session token, capped at 3 listeners, and gated by explicit host **Allow / Deny** approval.
- **DRM & platform respect:** EarShare uses standard OS APIs only and never bypasses DRM or app capture restrictions.

---

## Documentation & Licensing

- Specifications: [`Artifacts/PRD.md`](Artifacts/PRD.md) · [`Artifacts/ARCHITECTURE.md`](Artifacts/ARCHITECTURE.md) · [`Artifacts/DESIGN.md`](Artifacts/DESIGN.md) · [`Artifacts/RULES.md`](Artifacts/RULES.md) · [`Artifacts/TODO.md`](Artifacts/TODO.md)
- Decisions & Dependencies: [`docs/adr/ADR-006-naudio-version.md`](docs/adr/ADR-006-naudio-version.md) · [`THIRD_PARTY.md`](THIRD_PARTY.md)
