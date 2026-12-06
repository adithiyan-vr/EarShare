# Architecture: EarShare

Read PRD.md section 3 first. This design follows from what each operating system allows.

## 1. Core idea: anchor and copy (Windows)

- The **anchor** is the Windows default output. Windows plays to it normally.
- The app captures that audio with **WASAPI loopback** and renders **copies** to the extra outputs.
- **The anchor should be the slowest device** (usually Bluetooth). Faster copies can be delayed to match it. A copy can never be made earlier.
- Video players that compensate for the default device's delay keep doing so, so the anchor behaves like normal single-device playback.
- No custom audio driver is needed for the first versions.

```mermaid
flowchart LR
  APP[Movie / browser / music] --> MIX[Windows audio engine]
  MIX --> A[Anchor output<br/>e.g. Bluetooth earbuds A]
  MIX -- loopback capture --> CAP[CaptureService]
  CAP --> BUS[FanOutBus]
  BUS --> P1[Pipeline 1<br/>delay, drift, volume] --> O1[Wired earphones]
  BUS --> P2[Pipeline 2<br/>delay, drift, volume] --> O2[Bluetooth earbuds B]
  BUS --> LA[ListenAlongServer] -- Wi-Fi --> PH[Friend's phone browser]
```

## 2. Timing example

The numbers are illustrative. Measure real devices in spike S4.

| Anchor | Copy | What happens |
|---|---|---|
| Bluetooth, about 200 ms | Wired: capture and buffer about 60 ms | Add about 140 ms delay to wired. They match |
| Bluetooth A, about 200 ms | Bluetooth B: about 60 + 200 ms | B trails by about 60 ms. It cannot be removed in this mode |
| Wired, about 20 ms | Bluetooth: about 60 + 200 ms | Bad: Bluetooth trails by about 240 ms. The app must ask the user to make Bluetooth the default |

**Optional virtual-device mode (v1.0 research):** a virtual audio cable becomes the default and every real output is a delayable copy. This aligns outputs better, but the video player no longer knows the Bluetooth delay, so the user may need to set an audio offset in the player. Check a driver's licence before recommending or bundling it.

## 3. Technology stack

| Area | Choice | Reason |
|---|---|---|
| Windows language | C# on .NET 10 (LTS) | Approachable, good tooling |
| Windows audio | NAudio (pin 2.2.1 to start) | MIT-licensed, wraps WASAPI capture and playback. A newer 3.x line needs .NET 9 or later and replaces some classes used here, so decide before Phase 1 |
| Windows UI | WPF with MVVM | Mature, many learning resources |
| Listen Along server | ASP.NET Core Kestrel + WebSocket | Part of .NET |
| Listener | Plain HTML, JavaScript, Web Audio API | No install, works across phones |
| Android | Kotlin + Jetpack Compose | Official toolkit |
| Storage | Local JSON file | No database or account needed |
| Tests | xUnit (Windows), JUnit (Android) | Standard |

Cross-platform UI frameworks are not used at first: the hard part is native audio, which differs on every OS.

## 4. Windows components

| Component | Responsibility |
|---|---|
| `DeviceService` | List outputs, watch for connect, disconnect and default changes |
| `CaptureService` | Loopback capture from the anchor |
| `FanOutBus` | Copy each captured block to every active sink |
| `OutputPipeline` | One per extra output: ring buffer, delay, drift correction, volume, render |
| `SyncController` | Watch buffer levels and set each pipeline's resampling ratio |
| `CalibrationService` | Test click; later microphone-based measurement |
| `ProfileStore` | Save per-device settings |
| `ListenAlongServer` | Serve the listener page and audio frames |
| `SharingSession` | State machine that owns all of the above |

Dependency direction: UI → `SharingSession` → services. Services never reference the UI. `SharingSession` talks to audio services through interfaces defined in `EarShare.Core`, so Core stays free of NAudio.

## 5. Audio pipeline

1. **Capture:** the anchor's shared-mode mix format, usually 32-bit float.
2. **Normalise:** convert to 48 kHz stereo float (downmix if the anchor has more channels).
3. **Ring buffer:** one per sink, single producer and single consumer.
4. **Delay line:** target fill = base buffer + user delay.
5. **Drift correction:** each device has its own clock. Smooth the buffer fill error and adjust the resampling ratio by very small steps (start with a limit of ±0.5% and tune down).
6. **Volume:** per-output gain with a short ramp to avoid clicks.
7. **Render:** WASAPI shared mode, event-driven, starting at 50 ms buffer.

### Cases to handle

- Loopback capture sends no data while nothing is playing. Rebuild the delay after silence, or keep the stream alive with silence.
- On underrun, output silence and refill to the target. Never loop old audio.
- On overflow, drop the oldest audio and log a counter.
- **Never send captured audio back to the anchor.** It would feed back into the capture.
- The test click is played **only on the anchor**, so it travels the same capture-and-copy path as real audio. That makes it a fair sync test.

### Threads

| Thread | Rule |
|---|---|
| Capture callback | Copy data and return. No UI, disk or network calls |
| Render callbacks (one per output) | No allocation, blocking locks or logging |
| Control | Device events and sync decisions |
| UI | Reads state snapshots only |

## 6. Session states

```mermaid
stateDiagram-v2
  [*] --> Idle
  Idle --> Starting: Start
  Starting --> Sharing: pipelines ready
  Starting --> Idle: failure
  Sharing --> Degraded: an extra output lost
  Degraded --> Sharing: output returns
  Sharing --> Restarting: anchor changed
  Degraded --> Restarting: anchor changed
  Restarting --> Sharing
  Restarting --> Idle: no valid anchor
  Sharing --> Idle: Stop
  Degraded --> Idle: Stop
```

## 7. Listen Along protocol (first version)

- Host serves `http://<laptop-ip>:<port>/join?t=<token>` and shows it as a QR code.
- Listener taps **Listen** (browsers require a tap before playing sound).
- Host approves the listener, then streams binary WebSocket frames.

| Field | Size | Meaning |
|---|---|---|
| sequence | 4 bytes | Detect gaps |
| capture time (µs) | 8 bytes | Scheduling |
| PCM, 16-bit, 48 kHz, stereo, 20 ms | 3840 bytes | Audio |

- Raw PCM is about 1.5 Mbit/s per listener, which is simple and suitable for a good local network. Consider Opus or WebRTC later.
- Listener keeps a jitter buffer of 60 to 120 ms and schedules playback with `AudioBufferSourceNode`. `AudioWorklet` needs a secure (HTTPS) page, so it is not assumed.
- A phone listener will trail the anchor because of network buffering plus the phone's own output delay. Wired earphones on that phone help. Spike S3 measures it.
- Some public or college Wi-Fi networks block device-to-device traffic. A phone hotspot is the fallback.

### Security

- Off by default. Local network only. No internet relay.
- Random token for each session, expiring on stop.
- Host approves each listener and can remove them. Maximum 3.
- Plain HTTP is not encrypted: show a warning and advise using a trusted network.

## 8. Android design

| Part | Approach |
|---|---|
| Capability check | Android version, connected output types, LE Audio and broadcast support reported by Android |
| Spike S2 | Let audio play to Bluetooth, capture it with `AudioPlaybackCapture`, send a delayed copy to wired earphones with `AudioTrack.setPreferredDevice` |
| Consent | `RECORD_AUDIO` permission plus the MediaProjection prompt, run in a foreground service |
| Feedback | Mark our own playback as not capturable (`ALLOW_CAPTURE_BY_NONE`) so the copy is never captured again |
| Limits | Apps can block capture. A preferred device is a request that the system may not honour |
| LE Audio | Guide the user to the built-in sharing screen instead of rebuilding it |

Android's system APIs for routing one audio strategy to several devices are for privileged apps, so this project does not depend on them.

## 9. Other platforms (later)

- **macOS:** the built-in Multi-Output Device already covers the basic case. A native app could use Core Audio taps (macOS 14.2 or later).
- **Linux:** investigate PipeWire's combine-stream feature.
- **iOS:** browser listener only.

## 10. Data model

`%APPDATA%/EarShare/profiles.json`

```json
{
  "schemaVersion": 1,
  "devices": {
    "<windows-endpoint-id>": {
      "label": "Friend's earbuds",
      "volume": 0.3,
      "delayMs": 140,
      "delayMeasuredAgainst": "<anchor-endpoint-id>"
    }
  }
}
```

A delay is only valid for the anchor it was measured against.

## 11. Repository layout

```text
earshare/
  docs/            PRD, ARCHITECTURE, DESIGN, RULES, TODO
  AGENTS.md
  windows/
    EarShare.App/          WPF UI
    EarShare.Core/         session, sync, profiles (no Windows UI code)
    EarShare.Audio/        NAudio and WASAPI
    EarShare.ListenAlong/  server
    EarShare.Tests/
  web-listener/    index.html, listener.js
  android/
  spikes/          throwaway experiments
```

## 12. Testing

- **Unit:** ring buffer, delay maths, drift controller, state machine, profile loading.
- **Fake devices:** simulate clocks that run slightly fast or slow.
- **Measurement:** play a click, hold both earphones near one microphone, record, and measure the gap between clicks in an audio editor.
- **Soak:** 2-hour playback while logging buffer levels, underruns and overflows.
- **Hardware matrix:** wired, USB, classic Bluetooth, LE Audio, across at least 3 laptops.

## 13. Decisions

| ID | Decision | Trade-off |
|---|---|---|
| ADR-1 | Windows first | Mobile arrives later and with limits |
| ADR-2 | Anchor and copy, no custom driver | The anchor itself cannot be delayed |
| ADR-3 | Browser listener before native receiver | Higher latency, no install |
| ADR-4 | PCM over WebSocket first | More bandwidth, much simpler |
| ADR-5 | No cloud backend | Local network only |

## Appendix: starter code for spike S1

Console app with `dotnet add package NAudio --version 2.2.1`. **This has not been compiled or run.** It copies the default output to one other device at 30% volume, with a 60 ms safety buffer. The first argument is any extra delay in milliseconds (for example `dotnet run -- 140`). It has no drift correction.

```csharp
using System;
using System.Linq;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

const int BaseBufferMs = 60;     // cushion so the copy does not run dry
const float StartVolume = 0.3f;  // RULES.md: new outputs start at 30%

int delayMs = args.Length > 0 ? Math.Clamp(int.Parse(args[0]), 0, 500) : 0;

var enumerator = new MMDeviceEnumerator();
var anchor = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
var targets = enumerator
    .EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active)
    .Where(d => d.ID != anchor.ID)
    .ToList();

if (targets.Count == 0) { Console.WriteLine("Connect a second output first."); return; }

Console.WriteLine($"Anchor: {anchor.FriendlyName}");
for (int i = 0; i < targets.Count; i++)
    Console.WriteLine($"{i}: {targets[i].FriendlyName}");
Console.Write("Copy to number: ");
var target = targets[int.Parse(Console.ReadLine()!)];

using var capture = new WasapiLoopbackCapture(anchor);
var buffer = new BufferedWaveProvider(capture.WaveFormat) { DiscardOnBufferOverflow = true };

int bytes = capture.WaveFormat.AverageBytesPerSecond / 1000 * (BaseBufferMs + delayMs);
bytes -= bytes % capture.WaveFormat.BlockAlign;
var silence = new byte[bytes];

capture.DataAvailable += (_, e) =>
{
    // An empty buffer means startup, a pause or an underrun, so rebuild the delay.
    if (buffer.BufferedBytes == 0) buffer.AddSamples(silence, 0, bytes);
    buffer.AddSamples(e.Buffer, 0, e.BytesRecorded);
};

using var output = new WasapiOut(target, AudioClientShareMode.Shared, true, 50);
var quiet = new VolumeSampleProvider(buffer.ToSampleProvider()) { Volume = StartVolume };
output.Init(quiet);
capture.StartRecording();
output.Play();

Console.WriteLine("Sharing. Press Enter to stop.");
Console.ReadLine();
capture.StopRecording();
output.Stop();
```
