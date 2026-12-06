# PRD: EarShare (working name)

| Field | Value |
|---|---|
| Owner | Adithiyan V R |
| Version | 0.1 (draft) |
| Date | 6 December 2026 |
| Related files | ARCHITECTURE.md, DESIGN.md, RULES.md, TODO.md, AGENTS.md |

## 1. Problem

A laptop or phone usually plays audio to only one pair of earphones at a time. Two people who want to watch a movie on one laptop, each with their own earphones, have no simple way to do it.

## 2. Goal

Let two people (later up to four) hear the same audio from one source device, each on their own earphones, closely enough in sync that nobody is bothered by it.

### Non-goals

- **Literally zero latency.** Every audio path adds some delay, and Bluetooth adds the most. The goal is delay that is hard to notice.
- Bypassing DRM or copy protection.
- Recording or saving audio.
- Phone calls, microphone sharing or voice chat.
- Being a music or video streaming service.

## 3. Platform feasibility (read this first)

"Any combination, on both desktop and mobile" cannot be delivered by a normal app. The operating system decides what is possible.

| Combination | Windows laptop | Android phone | iPhone |
|---|---|---|---|
| Wired + classic Bluetooth | Yes, with our app | Unproven. Depends on the device (spike S2) | No known way for a third-party app |
| Classic Bluetooth + classic Bluetooth | Yes, with our app. Quality depends on the Bluetooth adapter | No public API for ordinary apps. Some makers build it in (e.g. Samsung Dual Audio) | Only Apple's built-in Audio Sharing (AirPods/Beats) |
| LE Audio + LE Audio | Built into recent Windows 11 on supported hardware | Built into some newer phones | Not covered by this project |
| Friend listens on their own phone over Wi-Fi | Yes, as host | Yes, as listener. As host only for apps that allow capture | Yes, as listener in the browser. Not as host |

"Yes, with our app" is the design expectation. Spikes S1 to S4 in TODO.md must confirm it on real hardware.

### What this means for the product

1. **Primary product:** a Windows app that copies system audio to extra outputs.
2. **Listen Along:** the host shows a QR code; a friend opens it on their phone and listens through that phone's earphones.
3. **Android app:** first tells the user what their phone can do. Direct multi-output ships only if spike S2 succeeds.
4. **iPhone:** listener only, through the browser.

## 4. Existing alternatives

| Alternative | What it does | Gap |
|---|---|---|
| Windows 11 Shared audio | Built in, two outputs | Needs Bluetooth LE Audio on the PC and both headsets. No wired or classic Bluetooth |
| Android Audio sharing | Built in on supported phones | Needs LE Audio hardware |
| Apple Audio Sharing | Built in on iPhone/iPad | AirPods and Beats only |
| macOS Multi-Output Device | Built in (Audio MIDI Setup) | Mac only, manual setup |
| Two Headphones (paid Windows app) | 2 to 4 mixed outputs with per-device delay | Windows only, paid |
| Voicemeeter | Free multi-output routing on Windows | Setup is confusing for casual users |
| 3.5 mm splitter | Cheap, no added delay | Wired only |

**Our angle:** a very simple free app (proposed, to be confirmed) that mixes wired and classic Bluetooth, guides the user through sync, and lets a friend join from a phone.

## 5. Users and scenarios

- **U1 Movie pair:** two friends watch a film on one laptop in a hostel, train or library.
- **U2 Study pair:** two students follow the same lecture video quietly.
- **U3 Third listener:** another friend has no spare Bluetooth connection and joins from their own phone.

## 6. Functional requirements

| ID | Requirement | Priority | Release |
|---|---|---|---|
| FR-01 | List active audio outputs with name and type | Must | v0.1 |
| FR-02 | Show the anchor output (the Windows default) and let the user add 1 to 3 extra outputs | Must | v0.1 |
| FR-03 | Start and stop sharing with one button | Must | v0.1 |
| FR-04 | Separate volume and mute for each extra output | Must | v0.1 |
| FR-05 | Delay slider (0 to 500 ms) for each extra output, with a test click | Must | v0.1 |
| FR-06 | Remember each device's volume and delay | Should | v0.1 |
| FR-07 | Survive disconnect and reconnect of any device without crashing | Must | v0.1 |
| FR-08 | Automatic drift correction over long playback | Must | v0.2 |
| FR-09 | Listen Along: QR join from a phone browser, up to 3 listeners | Should | v0.3 |
| FR-10 | Android: phone capability check with plain-language result | Should | v0.4 |
| FR-11 | Android: wired + Bluetooth sharing (only if spike S2 passes) | Could | v0.4 |
| FR-12 | Android: native Listen Along receiver | Could | v0.5 |
| FR-13 | Automatic delay calibration using the laptop microphone | Could | v1.0 |
| FR-14 | Tray icon and keyboard shortcut to start or stop | Could | v1.0 |

## 7. Non-functional requirements

These are targets to test against, not measured results.

| ID | Requirement |
|---|---|
| NFR-01 | When the anchor is the slowest device, extra outputs are within 40 ms of it after calibration |
| NFR-02 | When two similar Bluetooth devices are used, the copy trails the anchor by no more than 80 ms |
| NFR-03 | No audible dropouts in a 2-hour playback test on the reference hardware |
| NFR-04 | With drift correction, the offset between outputs changes by no more than 10 ms over 2 hours |
| NFR-05 | Average CPU use of 5% or less on a mid-range laptop |
| NFR-06 | A returning user can start sharing within 60 seconds of opening the app |
| NFR-07 | No audio is written to disk or sent to the internet. No account needed |
| NFR-08 | Supports Windows 10 (22H2) and Windows 11. Android app targets Android 10 and later |

**Lip-sync reference:** ITU-R BT.1359-1 puts the average detection threshold at about 45 ms for sound ahead of picture and 125 ms for sound behind it.

## 8. Key user stories and acceptance criteria

**US-1: Share a movie (FR-01 to FR-05)**
Given two earphones are connected to the laptop, when I pick the second one and press Start, then both play the same audio within 3 seconds.

**US-2: Fix an echo (FR-05)**
Given one listener hears audio earlier than the other, when I move the delay slider while the test click plays, then the change is audible immediately and is kept after I press Save.

**US-3: A device drops (FR-07)**
Given sharing is on, when an extra output disconnects, then the others keep playing, the app says which device was lost, and it rejoins when reconnected.

**US-4: Join from a phone (FR-09)**
Given Listen Along is on, when my friend scans the QR code on the same Wi-Fi, taps "Listen", and I approve them, then they hear the laptop's audio.

## 9. Risks

| Risk | Impact | Mitigation |
|---|---|---|
| Two Bluetooth streams stutter on a weak adapter | High | Test early (S1); show advice; suggest one wired output |
| Devices drift apart on long videos | High | FR-08 drift correction |
| Some protected content cannot be captured | Medium | Test with target apps; tell the user; never work around DRM |
| Android direct sharing turns out impossible | High for mobile | Ship capability check and Listen Along |
| Phone listener lags noticeably behind the video | Medium | Recommend wired earphones on that phone; document the limit |
| Windows adds wider built-in support | Medium | Focus on classic Bluetooth, wired and phone join |
| Loud sound on a new device | Safety | New outputs start at 30% volume |

## 10. Success measures

- 8 of 10 test pairs start sharing without help.
- 8 of 10 test listeners report no bothersome echo or lip-sync problem.
- NFR-03 and NFR-04 pass on at least 3 different laptops.

## 11. Open questions

1. Which laptop, phone and earphone models are the reference hardware?
2. Do any of them support LE Audio?
3. Free and open source, or something else?
4. Final product name (check that it is not already taken).
