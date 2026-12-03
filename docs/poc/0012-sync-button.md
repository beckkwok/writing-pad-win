# POC 0012: Sync button

Status: Implemented (POC)  
Date: 2026-12-03  
Related: POC 0001, POC 0011, issue #1

## Objective

Add a **Sync** button in the library that connects to the Slate and imports all
recorded pages into the application.

## Implemented

- Library toolbar:
  - editable Slate address
  - **Sync** button
  - progress ring
- `SlateSyncService`:
  - scans for the Slate advertisement
  - connects and discovers services
  - checks/authorizes the app ID
  - switches the pad to file-transfer mode
  - loops over file count, file info, download, CRC32, parse, and delete
- Each downloaded file:
  - saved as `raw-imports/<sha256>.bin`
  - parsed with `RecordedFileDecoder`
  - created as a library page if missing
  - tagged `imported`
  - skipped if a page already references the SHA-256 segment
- A pad file is deleted only after:
  - the raw file is saved locally
  - CRC verification passes
  - parsing succeeds
  - the page store is saved
- The newest pad file is kept on the Slate.
- Connection failures use the existing status model and actions.

## Test

UI wiring check with an invalid Slate address:

```text
Invalid Slate Bluetooth address.
Slate: connection problem
Wake the Slate, move closer, and retry.
```

108 core tests pass.

Actual hardware sync still needs a physical pad test.

## Limitations

- Sync imports each pad file as a separate page; it does not prompt for
  merge/continuation.
- No cancel button yet.
- The address is not stored in settings yet.
- Progress is text-based; no per-file progress bar.
- Sync requires the Slate to be awake and advertising.

## Follow-ups

- Store the last device address.
- Add cancel support.
- Add merge/continuation prompt after sync.
- Add hardware sync verification to the test checklist.
