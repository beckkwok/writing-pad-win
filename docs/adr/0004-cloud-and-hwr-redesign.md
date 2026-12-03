# ADR-0004: Cloud and HWR redesign

- Status: Accepted
- Date: 2026-12-02
- Owners: project team
- Related: ADR-0003, design doc

## Context

The Android app syncs through a private Wacom WebSocket service and sends page/node IDs to Wacom's handwriting API. The app also contains a shared hardcoded access key for Wacom account requests.

That cloud is undocumented, unstable, and tied to Wacom's account rights. The rebuild should not depend on it.

## Decision

Make the app **local-first** and treat cloud sync and handwriting recognition as optional providers.

```text
SyncProvider
  authenticate()
  listChanges()
  upload(change)
  download(change)
  resolveConflict()

RecognitionProvider
  recognize(pageOrStrokes, locale)
  search(query)
```

Confirmed MVP scope:

- Local-only storage and use.
- No sync backend.
- No handwriting recognition.
- Provider interfaces may be defined, but implementations are deferred.

Default behavior:

- Local notes work with no account.
- No automatic upload.
- No Wacom cloud credentials or secrets.
- Text search uses locally recognized text in SQLite FTS5.
- Recognition is opt-in and user-configured.

Candidate sync backends:

- WebDAV / network folder
- S3-compatible storage
- Custom self-hosted service
- No sync in MVP

Candidate recognition backends:

- Local model/runtime
- User-configured service
- No recognition in MVP

Conflict strategy:

- Per-note version and updated timestamp.
- Last-write-wins with conflict copy in v1.
- Operation log/CRDT only if needed later.

## Consequences

### Positive

- No dependency on Wacom's private cloud.
- No hardcoded secrets.
- Local notes are always usable.
- Users control where data goes.
- HWR/search can evolve independently.

### Negative / risks

- No built-in cross-device sync in MVP.
- Local HWR quality/performance must be evaluated.
- Sync conflict handling needs design and tests.

### Follow-ups

- Choose first sync backend after MVP.
- Choose local HWR option after a spike.
- Define consent and privacy UI for uploads.
- Never log note content or tokens.

## Alternatives considered

### Reuse Wacom Inkspace cloud API

Rejected: private, unstable, account/rights dependent, and requires a shared secret.

### Cloud-only storage

Rejected: breaks offline use and increases risk.

### No recognition capability

Acceptable for MVP, but text search/export-as-text is a useful later feature.

## Links

- `AGENTS.md` cloud behavior section
- Design: `docs/design/0001-writing-pad-windows-design.md`
