# Rules: EarShare

These apply to every contributor, human or AI. **MUST** rules cannot be skipped.

## 1. Product honesty

- MUST NOT claim "zero latency" in the app, store listing or README.
- MUST NOT mark a platform or device combination as supported until it has been tested on real hardware.
- Record each tested combination with device models and OS version.

## 2. Privacy, security and legality

- MUST NOT write captured audio to disk or send it to the internet.
- MUST NOT bypass DRM, capture restrictions or OS permissions.
- MUST NOT use private or privileged system APIs, or require root.
- Listen Along MUST be off by default, token-protected, host-approved and local-network only.
- No analytics or accounts without an explicit decision recorded in ARCHITECTURE.md.
- Logs contain no audio, tokens or personal names.

## 3. Audio safety

- MUST NOT send captured audio back to the device it was captured from. The test click is the only sound the app plays on the main output.
- MUST start new outputs at 30% app volume.
- MUST clamp gain to the range 0.0 to 1.0.
- MUST stop all streams cleanly on exit and on unhandled errors.

## 4. Real-time audio code

- In capture and render callbacks: no allocation where avoidable, no blocking locks, no file, network or UI calls, no logging.
- Buffers have a fixed maximum size. No unbounded queues.
- All sizes are aligned to the audio frame size.
- Time values carry units in the name: `delayMs`, `captureTimeUs`, `sampleRateHz`.
- One failing output MUST NOT stop the others.

## 5. Code style

**C#**
- Nullable reference types on; warnings treated as errors.
- `PascalCase` for types and methods, `camelCase` for locals, `_camelCase` for private fields.
- UI uses MVVM; no audio logic in code-behind.
- `EarShare.Core` has no dependency on WPF or NAudio.
- Dispose every audio object.

**Kotlin**
- Official Kotlin style; coroutines for async work; state exposed as `StateFlow`.

**JavaScript (listener)**
- Plain modern JavaScript, no build step, no external scripts (the page must work without internet).

**General**
- Small functions with clear names. Comments explain why, not what.
- No magic numbers for audio settings; keep them in one config class.

## 6. Testing

- Every bug fix adds a test, or a written manual test if it needs hardware.
- Sync, buffer and state logic MUST have unit tests.
- Report hardware tests honestly: "not tested" is a valid result.
- Run the 2-hour soak test before every tagged release.

## 7. Git

- `main` always builds.
- Branches: `feat/…`, `fix/…`, `spike/…`, `docs/…`.
- Commit format: `type: short summary` (`feat: add per-output delay slider`).
- Reference requirement IDs (`FR-05`) in pull requests.
- Never commit secrets, signing keys or recordings.
- Spike code stays in `spikes/` and is rewritten, not copied blindly, into the product.

## 8. Dependencies

- Check licence, maintenance and size before adding a package.
- Pin versions.
- Keep a `THIRD_PARTY.md` list.
- Do not bundle a third-party audio driver without permission under its licence.

## 9. Definition of done

- [ ] Meets the requirement's acceptance criteria
- [ ] Builds with no warnings
- [ ] Tests pass
- [ ] Tried on real hardware if it touches audio
- [ ] Error cases show a message from DESIGN.md
- [ ] Docs and TODO.md updated
