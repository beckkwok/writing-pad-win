# POC 0001: BLE import vertical slice

Status: Draft  
Date: 2026-12-02  
Stack: .NET 10 LTS + WinUI 3 + Win2D (ADR-0002)  
Hardware target: Bamboo Slate A4 / large  
POC shape: portable core + console BLE spike first, then WinUI/Win2D  
Fixtures: synthetic fixtures may be committed; real captures stay local

## Objective

Prove the highest-risk path first:

```text
scan -> identify Bamboo Slate -> connect -> authorize
     -> switch to file transfer -> download one recorded file
     -> CRC32 -> decompress -> parse points -> save raw + summary
```

This POC is successful when one real recorded page can be imported and inspected. Canvas editing and cloud features are out of scope.

## Non-goals

- Note editing, layers, eraser, undo/redo
- Live mode
- Cloud sync or HWR
- Full note library UI
- Android note migration
- Installer polish

## Proposed solution layout

```text
WritingPad.sln
src/
  WritingPad.Core/            net10.0 class library
  WritingPad.BleSpike/        net10.0 console BLE diagnostics
  WritingPad.Windows/         WinUI 3 app (added after BLE import works)
tests/
  WritingPad.Core.Tests/      xUnit
  WritingPad.TestFixtures/    synthetic fixtures; real captures local only
docs/
  adr/
  design/
  poc/
  sim/
```

Project references:

- `WritingPad.BleSpike` -> `WritingPad.Core`
- `WritingPad.Windows` -> `WritingPad.Core`
- `WritingPad.Core.Tests` -> `WritingPad.Core`
- `WritingPad.Core` must not reference WinUI, WinRT, or Windows-only packages.

## Core functions, in order

### 1. Protocol primitives and frame codec

Implement first, with no hardware dependency:

- `[tag][length][payload]` encoder/decoder
- command builders for auth, device info, mode, file transfer
- response parsers for ACK/NACK, device info, file count/info, upload start/end
- CRC32 helper
- typed protocol errors

Acceptance:

- unit tests for every frame used by the POC
- malformed/short frames fail cleanly
- no UI or BLE types in core

### 2. Advertisement matcher

Implement Wacom manufacturer-prefix detection:

```text
UG-DIS, MB-DIS, UG-CLR, UG-CAT, WA-VIP, WA-BBR
```

Return device family and data-session/user-confirmation state.

Acceptance:

- synthetic advertisement tests pass
- actual Bamboo Slate advertisement is logged and identified
- unknown devices are ignored

### 3. Windows BLE transport

Use `Windows.Devices.Bluetooth` behind a `BleTransport` interface.

Minimum operations:

- scan
- connect
- discover services
- enable notifications/indications
- write characteristic
- receive notification/indication
- disconnect

Acceptance:

- Bamboo Slate appears in scan
- expected GATT service/characteristics are found
- writes and notifications are serialized and logged
- Bluetooth-off and adapter-missing errors are explicit

### 4. Session state machine

States:

```text
Idle -> Scanning -> Connecting -> Discovering -> EnablingNotifications
     -> Authorizing -> Ready -> FileTransfer -> Done
```

Acceptance:

- one command in flight
- timeouts and retries are bounded
- disconnect and reconnect are visible to the UI
- state changes are testable with a fake transport

### 5. Authorization

- generate/store 6-byte app ID
- send authorize (`E7 06 <appID>`) first pairing
- send check-authorization (`E6 06 <appID>`) on later runs
- handle ACK/NACK and user-confirmation states

Acceptance:

- real Slate authorizes or reports a clear user-confirmation state
- app ID persists across app restarts
- errors are mapped to readable messages

### 6. Device info and note size

Read:

- device name
- firmware version
- battery
- current mode
- `NOTE_WIDTH` (param 3)
- `NOTE_HEIGHT` (param 4)

Acceptance:

- values are logged and stored for the session
- note width/height are treated as authoritative
- unknown model does not crash

### 7. File transfer vertical slice

Flow:

```text
switch to file-transfer mode
get file count
get oldest file info
download oldest file
receive raw bytes
verify CRC32
save raw bytes
parse
delete pad file only after durable local save
```

Acceptance:

- one real file downloads with correct CRC
- raw bytes are saved to disk with SHA-256
- parser summary shows point count, layer count, timestamp range
- CRC failure path does not delete the pad file

### 8. Decompressor and point parser

Implement:

- both header versions (`0x74623862`, `0x65698267`)
- predictive decompressor
- 8-byte record decoder
- BEGIN/MOVE/END/HOVER phase handling
- lost points and descriptors
- timestamp handling

Acceptance:

- synthetic fixtures pass
- one real Bamboo Slate file parses
- malformed files fail with a diagnostic report
- parser summary is deterministic

### 9. Raw archive and note summary

For POC, storage can be minimal:

```text
data/raw-imports/<sha256>.bin
data/raw-imports/<sha256>.json
```

JSON summary:

- source device
- firmware
- file version
- CRC
- point count
- layer descriptors
- time range
- parse warnings

Acceptance:

- raw file is never modified after receipt
- summary can be regenerated from raw file
- same parser version gives same summary

### 10. Minimal Win2D preview

Only after BLE/import works:

- render parsed strokes to a single Win2D canvas
- show page bounds and point count
- fit/zoom not required for POC

Acceptance:

- parsed Slate page is visible
- pressure variation is visible
- no UI-thread blocking during parse

## Suggested POC order

```text
Week 1
  - install .NET SDK + Windows App SDK tooling
  - create solution/layout
  - frame codec + CRC32 + tests
  - advertisement matcher + tests

Week 2
  - Windows BLE transport spike
  - scan + identify + connect to Bamboo Slate
  - enable notifications and log GATT traffic
  - session state machine + fake transport tests

Week 3
  - authorization
  - device info + note size
  - file-transfer mode + count/info
  - download one file + CRC + raw archive

Week 4
  - decompressor + parser + summary
  - minimal Win2D preview
  - POC demo and notes
```

This is an estimate for one developer familiar with C#. Adjust after the BLE spike.

## Success criteria

- Bamboo Slate is detected and identified by advertisement.
- App connects and authorizes with a generated app ID.
- One recorded file downloads with valid CRC.
- Decompression and point parsing succeed.
- Raw file and JSON summary are stored.
- A minimal preview renders the parsed page.
- BLE/protocol failures produce actionable diagnostics.

## Risks

| Risk | Mitigation |
|---|---|
| Windows does not expose Wacom manufacturer data | Log raw advertisement; fallback to name/address; inspect with a BLE diagnostic tool |
| Bamboo Slate firmware variant differs | Implement both file versions; log firmware and advertisement state |
| Windows pairing/bonding differs from Android | Test unpaired and paired states; do not copy Android `removeBond` behavior |
| WinUI 3/Windows App SDK setup friction | Validate SDK/tooling before protocol work |
| Win2D canvas performance | Keep POC canvas minimal; benchmark after import works |
| No hardware available | Use captured fixtures and a fake transport, but POC success requires real hardware |

## Open questions

1. Which firmware version does the Slate report?
2. Should the console spike write structured JSON logs, plain text logs, or both?
3. Does the Slate require Windows OS pairing before GATT connection, or can the app connect directly?

## POC log

### 2026-12-02 - tooling and core scaffold

- Installed .NET 10 SDK user-local at `C:\Users\beckk\.dotnet`.
- Installed official WinUI 3 C# templates.
- Created `WritingPad.slnx`, `WritingPad.Core`, `WritingPad.BleSpike`, and `WritingPad.Core.Tests`.
- Implemented frame codec, CRC32, Wacom advertisement matcher, and common command builders.
- 43 core tests passing.
- Console BLE watcher runs successfully.
- First 20-second scan did not detect a Wacom advertisement. The Slate may have been off, asleep, or connected to another host.

### 2026-12-02 - Slate detected

Second scan detected the Bamboo Slate A4:

```text
Address:          FC:01:94:D9:41:60
Name:             Bamboo Slate
RSSI:             -43 dBm
Company ID:       0x4755
Manufacturer data: 55 47 2D 43 4C 52 2E 73 61
ASCII:            UG-CLR.sa
Matched:          ColumbiaConsumer / DataSessionReady
```

Important: this Slate reports `UG-CLR.sa`, so it follows the
`COLUMBIA_CONSUMER` path, not `VIPER`. The app maps that to firmware
compliance level 2 (`Fw122Impl`). The parser/command path for the POC must
cover the Columbia Consumer firmware variant.

### 2026-12-02 - Columbia Consumer core path

Implemented the first Columbia Consumer-specific core pieces:

- `WacomDeviceProfile.ColumbiaConsumer`
  - firmware compliance level 2
  - `Fw010202` command family
  - scale `0.04`
  - pressure `334..2047`
  - name limit 26 bytes
- response parsers for ACK/NACK, file count, file info, upload start/end
- BCD timestamp parsing
- 56 core tests passing

### 2026-12-02 - first connect attempt

`WritingPad.BleSpike connect FC0194D94160` reached the device object but GATT
service discovery returned `Unreachable`. A follow-up scan no longer saw the
Slate advertising, so the pad had probably gone to sleep or turned off.

### 2026-12-02 - GATT and authorization attempt

Findings:

- The Slate uses a **random** BLE address:
  ```text
  Address: FC0194D94160
  Type:    Random
  ```
- Windows pairing failed, but GATT connection succeeded without pairing after
  several attempts.
- Service discovery succeeded and matched the expected profile:
  - command service `6e400001-...`
  - recording service `ffee0001-...`
  - real-time service `00001523-...`
  - events service `3a340720-...`
  - battery `180f`, device info `180a`
  - an additional `00001530-...` service, likely Nordic DFU
- Notifications were enabled on the command notify characteristic.
- Check authorization (`E6 06 <appID>`) returned NACK `0x07`
  (`not authorized for data session`).
- Authorize (`E7 06 <appID>`) did not complete; the pad disconnected.

Interpretation: the Slate is advertising in data-session-ready state
(`UG-CLR.sa`), not user-confirmation state (`UG-CLR`). A first authorization
likely requires the pad to be put into pairing/user-confirmation mode.

The app's onboarding string for device pairing is:

```text
device_pairing_title = "Hold for 6 Seconds"
```

So the expected user action is likely: hold the pad button for six seconds,
then scan for the `UG-CLR` (no `.sa`) advertisement.

Next action: put the Slate into user-confirmation/pairing mode (press/hold the
pad button until it signals pairing), then rerun:

```powershell
dotnet run --project src/WritingPad.BleSpike/WritingPad.BleSpike.csproj -- connect FC0194D94160 random
```

If it still refuses, the pad may need to be unpaired/reset from the previous
phone before a new central can authorize.

### 2026-12-02 - authorization succeeded

Pairing sequence that worked:

1. Hold the Slate button for about 6 seconds.
2. Scan for `UG-CLR` (no `.sa`) / `UserConfirmation`.
3. Connect immediately using the random address type.
4. `E6 06 <appID>` -> NACK `0x01` (not the previously authorized central).
5. `E7 06 <appID>` -> pad waits for confirmation.
6. Press the Slate button once.
7. Pad responds `E4 01 00` = user confirmation acknowledged.

Result:

```text
RX: E40100
User confirmation acknowledged.
```

Windows pairing was not required. GATT works unpaired with the random address.
The app ID is persisted locally under `%LOCALAPPDATA%\WritingPad\appid.hex`.

Next POC step: device info, switch to file-transfer mode, file count/info,
download, CRC32, decompression, and point parsing.

### 2026-12-02 - full BLE import succeeded

The complete Columbia Consumer import path worked:

```text
Device name:   Bamboo Slate
NOTE_WIDTH:    29700
NOTE_HEIGHT:   21600
Files on pad:  2
Oldest file:   1716 bytes, 2026-11-21T01:45:30Z
Download:      C8 01 BE
End:           C8 05 ED 1E 41 B8 07
CRC32:         0x07B8411E (matched)
File version:  0x74623862
Points:        482
Strokes:       2
Descriptors:   2
Lost points:   0
Raw file:      e19deec4f602bc9efe3a96bee8520db4c47a499a975c47f3a116e39bd6034879.bin
```

Raw and summary are stored under:

```text
%LOCALAPPDATA%\WritingPad\raw-imports\
```

This confirms the Columbia Consumer command set, file-transfer flow, CRC32,
decompressor, and recorded-point parser. The pad file was not deleted.

Next POC step: render the decoded 482 points with Win2D and compare the page
shape against the Slate notebook.

### 2026-12-02 - Win2D preview

Added `src/WritingPad.Windows`:

- WinUI 3 unpackaged app
- .NET 10 + Windows App SDK 2.7
- Win2D 1.4 `CanvasControl`
- loads the newest raw import and calls `RecordedFileDecoder`
- renders pressure-varying strokes with fit-to-content scaling

First render exposed a parser bug: recorded chunk-end sentinels
(`0xFFFF,0xFFFF,0xFFFF`) were being emitted as real points and expanded the
bounds to `65535`. Fixed by not updating the last point on `END` and skipping
`END` when no previous point exists. Added regression test and SIM entry
`SIM-20261202-recorded-chunk-end-outlier`.

After the fix, the preview renders readable handwriting. Next step is to
compare the preview against the physical notebook page and confirm orientation
and stroke shape.

### 2026-12-02 - pad file enumeration limitation

The pad had three files. The new "This is a testing" page was not the oldest,
and the protocol only exposes the oldest file. There is no known command to
list files or download by index.

Recorded in `ADR-0007`: importing a newer page requires downloading and then
deleting older pages. The import tool now:

1. Saves each raw file locally.
2. Deletes the oldest file from the pad after the local save.
3. Repeats until one file remains.
4. Imports the newest file and keeps it on the pad.

### 2026-12-02 - continuation design

Recorded the design for continuing a partial page in `ADR-0008`. On each import
the app will show two previews: merge into the previous page, or keep as a new
page. Merge appends a new layer and preserves raw import provenance; duplicate
strokes are kept.

### 2026-12-02 - live mode scope

Live mode is not part of the current POC. It is designed in `ADR-0009` and will
use the real-time service:

```text
B1 01 00
1524 notify / 1525 indicate
A2 start, A3 lost, A1 6-byte points
```

The next live-mode POC should prove incremental Win2D rendering and save the
session as a segment.

## SIM

Any test-breaking BLE, parser, or platform issue found during the POC must be recorded in `docs/sim/entries/` using `docs/sim/SIM-0000-template.md`.

