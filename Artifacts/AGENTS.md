# AGENTS.md

Instructions for AI coding agents working on **EarShare**.

## Project in one paragraph

EarShare lets several people hear the same audio from one device on their own earphones. The first product is a Windows app (C#, .NET 10, NAudio, WPF) that captures the default output with WASAPI loopback and copies it to extra outputs with per-device delay. Listen Along streams to a phone browser over the local network. Android (Kotlin, Compose) comes later and has strict platform limits. The owner is a first-year engineering student, so explain decisions simply.

## Read before working

1. `docs/PRD.md`: what and why, requirement IDs
2. `docs/ARCHITECTURE.md`: how
3. `docs/RULES.md`: constraints
4. `docs/TODO.md`: what is next
5. `docs/DESIGN.md`: for any UI work

If documents conflict, RULES wins, then PRD, ARCHITECTURE, DESIGN, TODO. Report the conflict.

## Commands

These apply once the projects exist. Update this section if they change.

```bash
# Windows (from windows/)
dotnet restore
dotnet build -warnaserror
dotnet test
dotnet run --project EarShare.App

# Android (from android/)
./gradlew assembleDebug
./gradlew test

# Listener page: served by the Windows app, no build step
```

## Working agreement

1. Pick the first unchecked item in the current TODO phase unless told otherwise.
2. State a short plan and the files you will touch.
3. Make small changes with tests.
4. Run build and tests. Show the real result.
5. Update TODO.md and its progress log.
6. Explain what changed and how to try it by hand.

## Ask the owner first

- Adding or replacing a dependency
- Changing an architecture decision (ADR) or a requirement
- Adding permissions, network features or any data collection
- Installing a driver or changing system audio settings
- Deleting files or rewriting Git history

## Never

- Invent a platform capability. Check official documentation, and say when something is unverified.
- Claim audio behaviour works when only unit tests ran. Real devices need a human test.
- Bypass DRM, use privileged APIs or record user audio.
- Weaken or delete a test just to make a build pass.

## Agent roles

Use these as separate agents or as hats worn one at a time.

| Role | Owns | Delivers | Checks |
|---|---|---|---|
| Planner | PRD, TODO | Small tasks linked to FR IDs | Scope matches the current phase |
| Windows Audio | `EarShare.Audio`, `EarShare.Core` | Capture, pipelines, sync | Real-time rules, no feedback loop |
| UI | `EarShare.App` | Screens from DESIGN.md | Keyboard and screen-reader use |
| Network | `EarShare.ListenAlong`, `web-listener` | Server and listener | Token, approval, off by default |
| Android | `android/` | Capability check, sharing | Never offers unsupported methods |
| QA / Reviewer | Tests, hardware matrix | Review notes and test results | Definition of done in RULES.md |

The reviewer should not be the agent that wrote the change.

## Handoff note format

```text
Task:          FR-xx / spike Sx
Changed:       files
Verified by:   commands run and results
Not verified:  what needs real hardware
Next:          one suggested step
```

## Example starting prompt

> Read AGENTS.md and the files in docs/. We are in Phase 0. Help me run spike S1. Explain each step simply, and record the results in spikes/RESULTS.md.
