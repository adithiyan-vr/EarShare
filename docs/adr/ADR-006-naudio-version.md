# ADR-006: Pin NAudio 2.2.1 for Windows Audio MVP

## Status

Accepted (2026-12-06)

## Context

`ARCHITECTURE.md` specifies choosing between NAudio `2.2.1` and NAudio `3.x` before starting Phase 1. NAudio `2.2.1` is stable, MIT-licensed, widely documented, and supports `WasapiLoopbackCapture`, `WasapiOut`, and `MMDeviceEnumerator` cleanly across .NET 8/10 on Windows.

## Decision

Pin `NAudio` to `2.2.1` in `EarShare.Audio` and isolate all NAudio types inside `EarShare.Audio` behind interfaces in `EarShare.Core`.

## Consequences

- `EarShare.Core` remains completely free of NAudio and WPF dependencies.
- Upgrading to NAudio 3.x later only requires changes inside `EarShare.Audio`.
