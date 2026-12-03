# ADR-0007: Recorded-file enumeration is oldest-first and destructive

- Status: Accepted
- Date: 2026-12-02
- Owners: project team
- Related: `docs/poc/0001-ble-import-poc.md`

## Context

The Columbia Consumer file-transfer protocol exposes only:

- file count
- oldest file info
- download oldest file
- delete oldest file

No command was found to list all files, select a file by timestamp, or download
a file by index. `GetFileInfo` always returns the oldest file, and
`DownloadOldestFile` always downloads that file.

The new test page "This is a testing" was not the oldest of three files, so it
could not be reached without removing the two older files from the pad.

## Decision

Implement sequential import:

1. Read file count.
2. Read oldest file info.
3. Download the oldest file.
4. Verify CRC32.
5. Save the raw file and summary locally.
6. Delete the oldest file from the pad only after the local save succeeds.
7. Repeat until one file remains.
8. Import the newest file and keep it on the pad.

The app must clearly communicate that browsing pad files is not supported and
that reaching a newer file requires consuming/deleting older files.

## Consequences

### Positive

- Newer files are reachable with the available protocol.
- Raw files are archived before deletion, so local data is not lost.
- The newest file can be preserved on the pad.

### Negative / risks

- Users cannot browse pad files in arbitrary order.
- Reaching a newer page deletes older pages from the pad.
- Interrupted import leaves the pad in a partially consumed state.
- The pad is not a long-term archive; local storage is the source of truth.

### Follow-ups

- Show an explicit warning before the first destructive import.
- Keep a local raw archive as the durable copy.
- Add a "keep newest on pad" option, already implemented in the spike.
- Investigate whether newer firmware has a non-destructive file-list command.

## Alternatives considered

### Try to guess a file-index command

Rejected for now: no evidence in the APK for a list/by-index command.

### Depend on the Android app for export

Rejected: the Windows rebuild should not require an Android device.

### Read pad memory directly

Rejected: outside the BLE protocol and not practical.

## Links

- POC: `docs/poc/0001-ble-import-poc.md`
- Protocol reference: `AGENTS.md`
