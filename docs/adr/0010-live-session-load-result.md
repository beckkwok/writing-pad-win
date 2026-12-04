# ADR-0010: Live-session load uses result codes and logs errors

Status: Accepted  
Date: 2026-12-04  
Related: POC 0013, issue #5, `LiveSessionStore`

## Context

`LiveSessionStore.LoadAsync` initially returned `null` for a missing session and
also returned `null` for corrupt or unreadable JSON. That hid the difference
between a normal "no snapshot" case and a real recovery failure. It also made
the nullable return value easy to misuse.

## Decision

`LoadAsync` returns `LiveSessionLoadResult` instead of a nullable list.

```text
Missing
Loaded
Corrupt
Unreadable
```

The result carries:

- status code
- loaded points (empty for non-loaded results)
- the original exception, when applicable

Callers must handle the status explicitly. Missing sessions are normal and do not
raise an error. Corrupt and unreadable sessions are logged by the UI and shown to
the user; they never return `null` for an exception path.

## Consequences

- There is no nullable `List<RecordedPoint>` from the loader.
- Corrupt/unreadable files remain diagnosable instead of silently disappearing.
- The UI can show a load warning and keep the app usable.
- Tests cover loaded, missing, corrupt, null-JSON, and unreadable paths.
- Logging failures are non-fatal and reported through `Debug.WriteLine`.

## Related

- `src/WritingPad.Core/Live/LiveSessionStore.cs`
- `tests/WritingPad.Core.Tests/Live/LiveSessionStoreTests.cs`
- `docs/poc/0013-live-autosave.md`
