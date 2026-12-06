# To-Do: EarShare

Work top to bottom. Do not start a phase until the previous exit check passes. Time estimates are rough guesses for one part-time beginner.

## Phase 0: Prove it works (1 to 2 weeks)

- [ ] Write down reference hardware: laptop, Bluetooth adapter, phone, earphones
- [ ] Try what already exists (Windows Shared audio, Voicemeeter, splitter) and note what annoys you
- [x] Install .NET 10 SDK, Visual Studio or VS Code, Git
- [ ] **S1** Windows: run the starter code in ARCHITECTURE.md with Bluetooth as the main output and wired as the copy, then Bluetooth + Bluetooth
  - [ ] Note whether changing or muting the main output volume in Windows also affects the copy
  - [ ] Try the apps you actually watch with, and note any that give silence
- [ ] **S2** Android: Bluetooth plays normally, delayed captured copy goes to wired earphones
- [ ] **S3** Listen Along: send a test stream from laptop to a phone browser over Wi-Fi
- [ ] **S4** Measure the real delay between outputs for each combination

**Exit check:** S1 plays on two outputs for 30 minutes. Results of S1 to S4 are written in `spikes/RESULTS.md`, including failures.

## Phase 1: Windows MVP, v0.1 (3 to 4 weeks)

- [x] Decide between NAudio 2.2.1 and 3.x, and record it as an ADR
- [x] Create the solution and projects from the repository layout
- [x] `DeviceService`: list outputs and react to changes (FR-01, FR-07)
- [x] `CaptureService` on the default output (FR-02)
- [x] `FanOutBus` and one `OutputPipeline` per extra output (FR-02)
- [x] Per-output volume and mute (FR-04)
- [x] Delay line and test click (FR-05)
- [x] `ProfileStore` (FR-06)
- [x] `SharingSession` state machine (FR-03, FR-07)
- [x] Home screens and messages from DESIGN.md
- [x] Unit tests for buffer, delay and state logic

**Exit check:** user stories US-1 to US-3 pass. A friend can set it up without your help.

## Phase 2: Stay in sync, v0.2 (2 to 3 weeks)

- [x] Log buffer levels, underruns and overflows
- [x] `SyncController` with adaptive resampling (FR-08)
- [x] Tests with simulated fast and slow device clocks
- [ ] 2-hour soak test on each combination

**Exit check:** NFR-01 to NFR-05 measured and recorded.

## Phase 3: Listen Along, v0.3 (3 weeks)

- [x] Kestrel server and WebSocket frames (FR-09)
- [x] Listener page with Listen button and jitter buffer
- [x] QR code, session token, approve and remove listener
- [x] Handle Windows Firewall prompt and blocked Wi-Fi with a clear message
- [ ] Test on one Android phone and one iPhone

**Exit check:** US-4 passes. Listener delay is measured and written in the help text.

## Phase 4: Android, v0.4 (3 to 4 weeks)

- [x] Set up Android Studio and a Compose project
- [x] Capability check screen (FR-10)
- [ ] Go or no-go on wired + Bluetooth from S2 results
- [x] If go: foreground service, consent flow, delayed copy (FR-11)
- [x] If no-go: link to built-in sharing and Listen Along

**Exit check:** the app never offers a method that fails on the test phone.

## Phase 5: Receiver and polish, v0.5 to v1.0

- [x] Native Android receiver (FR-12)
- [ ] Microphone auto-calibration using cross-correlation (FR-13)
- [x] Tray icon and shortcut (FR-14)
- [x] Accessibility pass
- [ ] Test on 3 laptops and with 10 pairs of users (PRD section 10)
- [ ] Installer, README, privacy note, `THIRD_PARTY.md`
- [ ] Release on GitHub

## Later ideas

- [ ] Opus or WebRTC transport
- [ ] Virtual-device mode research
- [ ] Linux and macOS versions

## Progress log

| Date | What was done | Result / blocker |
|---|---|---|
| 2026-12-06 | Planning documents drafted | Next: Phase 0 |
| 2026-12-06 | Built Windows (.NET 10 WPF + NAudio 2.2.1 + Kestrel), Web Listener, and Android Compose apps with logo | Unit tests & builds pass; real-hardware audio/device tests pending |
