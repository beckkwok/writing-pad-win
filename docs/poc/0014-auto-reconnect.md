# POC 0014: Automatic Slate reconnect

Status: Implemented (POC)  
Date: 2026-12-04  
Related: POC 0011, POC 0013, issue #2

## Objective

Recover a live-mode session after the Slate disconnects, sleeps, or is
power-cycled, without discarding unsaved points.

## Implemented

- `ReconnectPolicy` in Core:
  - bounded exponential backoff
  - default 8 attempts
  - delays: 1s, 2s, 4s, 8s, then capped at 15s
- `LiveModeSession.StartAsync` accepts a configurable advertisement timeout.
  - normal start: 60s
  - reconnect attempt: 10s
- Live page reconnect loop:
  - saves the current session to `last-session.json`
  - keeps points in memory
  - shows `Reconnecting... attempt n/8`
  - creates a fresh BLE session per attempt
  - resumes timers and live mode on success
  - logs each failed attempt
  - stops with a clear failure message after the attempt limit
- During reconnect:
  - Start is disabled
  - Stop remains available to cancel
  - Save as page remains available
  - Back/Close still go through the unsaved-drawing prompt

## Status behavior

```text
Slate: reconnecting
Reconnecting... attempt 1/8
...
Reconnected. Live mode active.
```

On failure:

```text
Could not reconnect to the Slate.
Your drawing is saved locally; save as page or try again.
```

## Tests

- `ReconnectPolicy` unit tests cover delay sequence, capping, and invalid input.
- 118 core tests pass.
- WinUI build succeeds.

## Deferred

- Fake BLE transport integration test.
- Hardware disconnect, sleep/wake, walk-out-of-range, and power-cycle tests.
- Configurable reconnect attempts/delay in settings.
- Reconnect progress in the taskbar/notification.
