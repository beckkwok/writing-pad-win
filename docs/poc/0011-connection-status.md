# POC 0011: Connection status and failure handling

Status: Implemented (POC)  
Date: 2026-12-03  
Related: POC 0001, POC 0003, ADR-0006

## Objective

Make the Slate connection state visible and reduce the risk of losing live
points when the pad disconnects.

## Status model

Core states:

```text
NotConnected
Scanning
Connecting
Authorizing
Connected
Live
Reconnecting
Failed
```

Failure reasons:

```text
BluetoothUnavailable
PermissionDenied
PadNotAdvertising
ConnectFailed
ServiceDiscoveryFailed
CharacteristicMissing
AuthorizationRequired
AuthorizationTimeout
ModeSwitchFailed
WriteFailed
NotificationTimeout
PadDisconnected
DownloadTimeout
CrcMismatch
UnsavedData
```

Each failure carries:

- a user-facing message
- a suggested action
- whether unsaved data is at risk

## UI

- Global status bar in `MainWindow`
  - `Slate: not connected`
  - `Slate: looking for pad`
  - `Slate: connecting`
  - `Slate: authorizing`
  - `Slate: connected`
  - `Slate: live mode active`
  - `Slate: connection problem`
- Status colors: gray, amber, green, red.
- Live mode also shows detailed status text.
- On unexpected disconnect, unsaved live points are written to:
  ```text
  %LOCALAPPDATA%\WritingPad\live\last-session.json
  ```
- Live points remain in memory; the user can use **Save as page**.

## Failure situations and actions

| Situation | User action |
|---|---|
| Bluetooth unavailable | Turn on Bluetooth and retry. |
| Bluetooth permission denied | Allow Bluetooth access in Windows Settings. |
| Pad not advertising | Wake the Slate, press its button, and retry. |
| Connection failed | Wake the pad, move closer, and retry. |
| Service discovery failed | Reconnect the Slate and retry. |
| Required service/characteristic missing | Reconnect; check model/firmware if persistent. |
| Authorization required | Press the Slate button to confirm. |
| Authorization timed out | Press the Slate button and retry. |
| Mode switch failed | Reconnect the Slate and retry. |
| Write failed | Move closer, wake the Slate, and reconnect. |
| No response from pad | Wake the Slate and retry. |
| Pad disconnected | Save as a page, then reconnect. Unsaved live points are retained locally. |
| File download timed out | Keep the Slate awake and retry; the file remains on the pad. |
| CRC mismatch | Retry the download; do not delete the pad file. |
| Unsaved live points | Save as a page before leaving live mode. |

## Data-loss prevention

- Imported pad files remain on the pad until local save and CRC verification succeed.
- Live points are appended locally and auto-saved to `last-session.json` on stop or disconnect.
- A disconnect does not clear the live point buffer.
- The user is told to save before closing.

## Tests

Added 19 unit tests covering:

- connected/non-connected states
- every BLE failure reason produces a message and action
- unsaved-data flag on pad disconnect
- CRC failure keeps the file on the pad
- state-machine transition notifications

105 core tests pass.

Manual UI check:

```text
Initial: Slate: not connected
Invalid address start: Slate: connection problem
```

## Limitations

- The status bar currently reflects the live-mode BLE session.
- Recorded import still uses the separate BleSpike CLI; it is not yet integrated
  into the Windows UI.
- Automatic reconnect/backoff is not implemented yet.
- Hardware disconnect and reconnect behavior still needs a physical pad test.
