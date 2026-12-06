# EarShare

Listen together on one device, each person on their own earphones.

> **Honesty notice:** EarShare never claims zero latency. Every audio path adds some delay (especially Bluetooth). On Windows, EarShare sets the slowest device as the Main output and delays faster copies to match it.

## Project Structure

- `windows/` — Windows desktop app (.NET 10, C#, WPF, NAudio WASAPI loopback, ASP.NET Core Kestrel Listen Along server)
  - `EarShare.Core/` — Platform-independent session state machine, ring buffers, delay/drift sync, profile storage, QR matrix generator
  - `EarShare.Audio/` — NAudio 2.2.1 WASAPI loopback capture, device enumeration, per-output WASAPI shared-mode playback, anchor-only test click
  - `EarShare.ListenAlong/` — Local-network Kestrel HTTP + WebSocket server for phone browser listeners
  - `EarShare.App/` — WPF MVVM desktop application with dark/light theme, system tray, keyboard shortcuts, and EarShare logo
  - `EarShare.Tests/` — xUnit test suite covering ring buffers, delay/drift sync, state machine, profiles, QR generation, and Listen Along framing
- `web-listener/` — Plain HTML/JS Web Audio listener page served by Listen Along (no build step, no external scripts)
- `android/` — Kotlin + Jetpack Compose Android app with capability check, Listen Along receiver + QR scanner, and guarded Wired + Bluetooth sharing check
- `Designs/` — Source SVG logo (`earshare-logo.svg`)
- `Artifacts/` — Project specifications (`PRD.md`, `ARCHITECTURE.md`, `DESIGN.md`, `RULES.md`, `TODO.md`, `AGENTS.md`)

## Running on Windows

```powershell
cd windows
dotnet restore
dotnet build -warnaserror
dotnet test
dotnet run --project EarShare.App

# Export standalone single-file .exe to dist\EarShare.exe
dotnet publish EarShare.App\EarShare.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o ..\dist
```

## Building Android

```powershell
cd android
.\gradlew.bat assembleDebug
.\gradlew.bat testDebugUnitTest
```

## Privacy & Safety

- No audio is written to disk or sent to the internet.
- Listen Along is off by default, local-network only, protected by a per-session token, and requires host approval (max 3 listeners).
- New shared outputs always start at 30% app volume.
- Captured audio is never routed back to the Main output device.
