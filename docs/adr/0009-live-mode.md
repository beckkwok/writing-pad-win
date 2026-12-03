# ADR-0009: Live mode real-time streaming

- Status: Accepted
- Date: 2026-12-02
- Owners: project team
- Related: ADR-0008, POC, design doc

## Context

The Android app has a Live Mode: the pad sends points in real time and the app
draws them immediately on the canvas. It uses the real-time GATT service
instead of recorded-file transfer.

Protocol path:

```text
switch mode: B1 01 00
service:     00001523-1212-efde-1523-785feabcd123
notify:      00001524-1212-efde-1523-785feabcd123
indicate:    00001525-1212-efde-1523-785feabcd123
```

Frame types:

```text
A2 ...              real-time start / path descriptor
A3 02 <lost LE16>   lost points; timestamp += count * 5 ms
A1 ...              repeated 6-byte point records
```

Point record:

```text
x uint16 LE, y uint16 LE, pressure uint16 LE
```

Nominal interval: 5 ms.

The current Windows POC implements recorded-file import only. Live mode is not
implemented yet.

## Decision

Implement live mode as a separate session that:

1. Switches the pad to real-time mode.
2. Subscribes to both real-time notify and indicate characteristics.
3. Parses `A2`, `A3`, and `A1` frames.
4. Reassembles 6-byte point records across notification boundaries.
5. Applies the same Columbia Consumer coordinate transform and pressure
   normalization used for recorded pages.
6. Renders points incrementally on Win2D with UI-thread batching.
7. Saves the live session as a segment using the ADR-0008 continuation model.
8. Returns the pad to ready mode when the user stops.

Live mode must not block the UI thread per point. Buffer and batch rendering at
display rate.

## Consequences

### Positive

- Immediate visual feedback while writing.
- Reuses the same transform, pressure, and note model as recorded import.
- Live sessions can be saved and continued like recorded segments.

### Negative / risks

- Real-time GATT notifications can be bursty or split across packets.
- Windows BLE scheduling may add latency.
- Lost-point and timestamp handling must be correct.
- A disconnect mid-session must preserve the partial segment.
- Mode switching can leave the pad in an unexpected state if interrupted.

### Follow-ups

- Add a fake transport that emits `A1/A2/A3` fixtures.
- Build a minimal live canvas spike.
- Measure latency and dropped points on the Slate.
- Add save/cancel and partial-session recovery.
- Test switch back to ready/file-transfer mode.

## Open questions

1. Should a live session be saved automatically on exit, or only on explicit
   "Save"?
2. Should a live session continue the previous page by default, or always ask
   using the ADR-0008 prompt?
3. Should rendering batch at 30 fps or 60 fps?
4. Should lost points be surfaced to the user?
5. Should live mode use a separate window/page or a full-screen canvas?

## Alternatives considered

### Recorded-only workflow

Rejected: it loses the immediate-feedback use case.

### Poll GATT characteristics

Rejected: the pad pushes notifications; polling adds latency and complexity.

### Render every point immediately on the UI thread

Rejected: likely to cause jank at high point rates.

## Links

- Protocol reference: `AGENTS.md`
- ADR-0008: Page continuation and append import
- Design: `docs/design/0001-writing-pad-windows-design.md`
