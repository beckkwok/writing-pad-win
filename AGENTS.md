# AGENTS.md

## 0. Purpose

This repository is a reverse-engineering and rebuild workspace for the Wacom Inkspace / Bamboo Spark Android app.

Target artifact:

```text
com-wacom-mate.apk
package: com.wacom.mate
version: 2.5.2 (versionCode 1900127)
minSdk: 19
targetSdk: 26
```

The APK was inspected statically with REA 6.8.0 and jadx-headless-mcp 0.7.1. No runtime BLE capture or device execution was performed. Treat all findings below as static-analysis observations unless explicitly marked as observed runtime behavior.

Goal: rebuild the app with modern Android technology while remaining interoperable with the existing Wacom writing pads.

## 1. Rebuild strategy

### Preserve

These are compatibility-critical and should be reimplemented exactly:

- BLE advertisement parsing and Wacom device-type detection
- GATT service/characteristic UUIDs
- Authorization / app-ID handshake
- Command frame format `[tag][length][payload]`
- Mode switching
- File count / file info / download / delete flow
- CRC32 verification
- Recorded-file decompression
- 8-byte point-record decoding
- Real-time 6-byte point decoding
- Pressure normalization and coordinate transform

### Replace

Recommended modern stack:

- Kotlin, coroutines, Flow
- Jetpack Compose for UI, or AndroidX Views if a faster migration is desired
- AndroidX throughout
- Foreground service with `connectedDevice` type
- Modern BLE permission model
- Room or SQLDelight for new local storage
- WorkManager for background sync
- DataStore or encrypted storage for settings/tokens
- Kotlin serialization or protobuf for new payloads
- Dependency injection (Hilt/Koin)
- Activity Result APIs for permissions and Bluetooth enable
- MediaStore/SAF for exports

### Avoid copying

- Do not copy Wacom firmware binaries or proprietary assets.
- Do not copy the hardcoded access-key constant found in `OkHttpCaller`.
- Do not assume the Wacom cloud API is public or stable.
- Do not redistribute proprietary text or images from the APK.
- Use this analysis for lawful interoperability, migration, and research only.

### Storage migration decision

The current app stores notes in a proprietary native LevelDB-backed diff-sync store. Direct compatibility with that file format is not proven.

Recommended options:

1. Keep the old app installed as a migration bridge and export/import notes.
2. Build an importer that reads legacy SQLite `.vg` files if present.
3. Reverse-engineer the native LevelDB format only if direct migration is required.
4. For new notes, define a clean modern schema and keep a raw pad-file archive for future reprocessing.

## 2. High-level architecture

### Current app

```text
LauncherActivity
  -> IntroductionActivity (onboarding)
  -> LibraryActivity (main UI)
       -> PreviewActivity
            -> EditNoteActivity
            -> SplitNoteActivity
       -> LiveModeActivity
       -> TextSearchActivity
       -> ExportAsTextActivity
       -> SettingsActivity
       -> PairNewSparkActivity

SmartpadService
  -> SparkController
       -> SmartPadConnection
       -> SmartPadDeviceInfo
       -> SmartPadFileSync
       -> SmartPadLiveMode
       -> SparkDataProcessor

MateCloudManager
  -> CloudStorage
       -> WebSocket sync
       -> LevelDB diff-sync store
```

### Note model

```text
Note (document)
  +-- Page
        +-- Layer
              +-- Stroke (data node)
```

Note IDs and document IDs are UUID-based sync payloads. Page IDs are used by the cloud handwriting API.

## 3. BLE connection

### Advertisement detection

`SmartPadScanner` parses manufacturer-specific advertisement data and identifies the device family and state.

| Manufacturer prefix | DeviceType |
|---|---|
| `UG-DIS` / `UG-DIS.sa` | `DISCOVERY` |
| `MB-DIS` / `MB-DIS.sa` | `MONT_BLANC` |
| `UG-CLR` / `UG-CLR.sa` | `COLUMBIA_CONSUMER` |
| `UG-CAT` / `UG-CAT.sa` | `COLUMBIA_CREATIVE` |
| `WA-VIP` / `WA-VIP.SI` | `VIPER` |
| `WA-BBR` / `WA-BBR.SI` | `BARBERA` |

Suffix `.sa` / `.SI` indicates data-session-ready. The other state is user-confirmation.

Observed in the Windows POC: a Bamboo Slate A4 advertises `UG-CLR.sa` with company ID `0x4755`, which maps to `COLUMBIA_CONSUMER` in the data-session-ready state. The app maps `COLUMBIA_CONSUMER` to firmware compliance level 2 (`Fw122Impl`).

### Connection flow

1. Scan BLE advertisements.
2. Identify device type from manufacturer data.
3. `BleClient.processConnect()` removes an existing Android bond via reflection.
4. Call `BluetoothDevice.connectGatt(context, autoConnect, callback)`.
5. Discover services.
6. Enable notifications/indications on all characteristics with CCCD `00002902-0000-1000-8000-00805f9b34fb`.
7. Authorize or check authorization with the 6-byte app ID.
8. Switch mode.
9. Transfer files or start live mode.

### Reconnect

- The app scans for the stored MAC address and reconnects.
- `SmartPadClient.onDisconnect()` schedules reconnect after `autoconnectDelayInMillis`.
- `SmartpadService` keeps a foreground notification while connected.

## 4. GATT profile

| Purpose | Service | Characteristics |
|---|---|---|
| Command write | `6e400001-b5a3-f393-e0a9-e50e24dcca9e` | write `6e400002-...`, notify `6e400003-...` |
| Recording / file transfer | `ffee0001-bbaa-9988-7766-554433221100` | write `ffee0002-...`, notify `ffee0003-...`, indicate `ffee0004-...` |
| Real-time transfer | `00001523-1212-efde-1523-785feabcd123` | notify `00001524-...`, indicate `00001525-...` |
| System events | `3a340720-c572-11e5-86c5-0002a5d5c51b` | notify `3a340721-...` |
| Battery | `0000180f-0000-1000-8000-00805f9b34fb` | `00002a19-...` |
| Device info | `0000180a-...` | `2a29`, `2a24`, `2a25`, `2a26`, `2a28`, `2a50` |

CCCD: `00002902-0000-1000-8000-00805f9b34fb`.

## 5. Protocol framing

All command/response frames:

```text
[tag:1 byte][length:1 byte][payload:length bytes]
```

`length` counts payload bytes only.

Important tags and frame examples are listed below. Some tags are firmware-specific, legacy, or overlap between request/response directions.

## 6. App -> pad commands

### Handshake / authorization

| Frame | Purpose |
|---|---|
| `E6 06 <6-byte appID>` | Check app ID / check authorization |
| `E7 06 <6-byte appID>` | Authorize / first pairing |
| `E3 01 01` | Connection confirmation needed |
| `E3 01 00` | Connection confirmation not needed |
| `E5 01 00` | Connection confirmation success |
| `E4 01 00` | User confirmation acknowledged |

App ID is 6 random bytes generated with `SecureRandom`, stored as hex in SharedPreferences key `applicationID`.

### Device information

| Frame | Purpose |
|---|---|
| `BE 01 00` | Get device ID |
| `ED 01 00` | Get ESN |
| `BB 01 00` | Get device name |
| `DB 01 00` | Get device name (FW020102 variant) |
| `B6 01 00` | Get date/time |
| `D6 01 00` | Get date/time (FW020102 variant) |
| `B7 01` | Get firmware version |
| `B7 00` | Get firmware version (FW020103 variant) |
| `B9 01 00` | Get battery / charging state |
| `E8 01 00` | Get current mode |
| `EA 02 <paramId LE16>` | Get parameter |
| `EC 06 <paramId LE16><value LE32>` | Set parameter |
| `40 00` | Get supported parameters |

Geometry parameters:

```text
NOTE_WIDTH  = 3
NOTE_HEIGHT = 4
```

### Configuration

| Frame | Purpose |
|---|---|
| `B6 06 <UX timestamp 6 bytes>` | Set date/time |
| `BB <len> <name chunk>` | Set device name; max 26 bytes, 18-byte chunks |
| `E1 01 00` | Reset to defaults |
| `E2 01 00` | Format memory / delete all files |

### Modes

| Frame | Purpose |
|---|---|
| `B1 01 00` | Switch to real-time mode |
| `B1 01 01` | Switch to file-transfer/upload mode |
| `B1 01 02` | Switch to ready mode |

### File transfer

| Frame | Purpose |
|---|---|
| `C1 01 00` | Get file count |
| `CC 01 00` | Get oldest file info |
| `C3 01 00` | Download oldest file |
| `CA 01 00` | Delete oldest file |
| `CA 01 01` | File transfer failed (legacy) |
| `C5 01 00` | Get oldest file (legacy) |

### Firmware update

| Frame | Purpose |
|---|---|
| `B2 01 00` | Request BLE firmware update |
| `B2 01 01` | Request MCU firmware update |
| `D1 01 BE` | Firmware update start |
| `D1 05 ED` | Firmware update end |
| raw chunks, no tag | Firmware image chunks in legacy FW000100 flow |

### Disconnect

| Frame | Purpose |
|---|---|
| `F0 01 00` | Force disconnect and go idle |
| `F0 01 01` | Force disconnect but keep state |

## 7. Pad -> app messages

### Tagged responses

| Tag / frame | Meaning |
|---|---|
| `B3 01 00` | ACK |
| `B3 01 xx` | NACK; xx = 1 general, 2 invalid state, 3 readonly parameter, 4 reserved, 5 unknown command, 6 user-confirmation in progress, 7 not authorized for data session |
| `50` | Check-auth success |
| `51` | Check-auth failure |
| `52` | Auth failure |
| `53` | Auth success |
| `54` | Auth timed out |
| `E4 01 00` | User confirmation acknowledged / connection confirmation OK |
| `E4 01 01` | User confirmation timed out / connection confirmation timeout |
| `E3 ...` | Supported parameters (newer; overlaps request tag) |
| `BA ...` | Battery state |
| `BD ...` | Date/time |
| `BF ...` | Device ID |
| `BC ...` | Device name |
| `F2 ...` | ESN |
| `B8 ...` | Firmware version |
| `E9 ...` | Device mode |
| `EB ...` | Parameter value |
| `C2 02 <count LE16>` | File count |
| `CF 0A <size LE32><date 6 bytes>` | Oldest file info |
| `C7 04 <size>` | Oldest file size (legacy) |
| `CD 06 <date>` | Oldest file date (legacy) |
| `C8 01 BE` | File upload started |
| `C8 05 ED <CRC32 LE32>` | File upload ended |
| `C8 01 ED` | File upload ended discovery (legacy) |
| `C9 04 <CRC32 BE32>` | CRC value received (legacy) |
| `D3 01 00` | Firmware update success |
| `D3 01 01` | Firmware update failure |
| `CB 01` | Button pressed |
| `EF` | User confirmation in progress event |
| `F1 02 <battery><charging>` | Battery state event |
| `22 <len> <data>` | Barcode scan record chunks |
| `A6` | Real-time new layer |
| `A2 ...` | Real-time start packet |
| `A3 02 <lost LE16>` | Real-time lost points |
| `A1 ...` | Real-time point data |

### Untagged streams

| Characteristic | Data |
|---|---|
| `ffee0003` / `ffee0004` | Recorded file bytes |
| `6e400003` | Command responses/events |
| `3a340721` | System events |
| `1524` / `1525` | Real-time point stream |

### Standard GATT data

Possible reads/notifications:

- Battery level `2a19`
- Manufacturer `2a29`
- Model `2a24`
- Serial `2a25`
- Firmware revision `2a26`
- Software revision `2a28`
- PnP ID `2a50`

## 8. File transfer flow

1. Switch to file-transfer mode: `B1 01 01`.
2. Get file count: `C1 01 00` -> `C2 02 <count LE16>`.
3. If count is zero, sync complete.
4. Get oldest file info: `CC 01 00` -> `CF 0A <size LE32><BCD date 6>`.
5. Download oldest file: `C3 01 00` -> `C8 01 BE`.
6. Receive file bytes on recording-mode notify/indicate.
7. End response: `C8 05 ED <CRC32 LE32>`.
8. Verify CRC32.
9. Parse file, save note.
10. Delete oldest file: `CA 01 00` -> ACK.
11. Loop until count is zero.

On CRC failure: retry or delete, with a retry limit.

## 9. Recorded file format

The pad transfer is a custom compressed point log, not SVG/PDF/WILL.

### Header

```text
offset 0: uint32 LE version
```

| Version | Meaning | Compressed stream offset |
|---|---|---|
| `0x74623862` | older layout | 4 |
| `0x65698267` | newer layout | 16 |

For `0x65698267`, bytes 4..15 are skipped/unparsed by the decompressor.

### Decompression

Custom 16-bit, 4-channel, 2nd-order predictor.

```text
history = 3 blocks x 4 int16 channels, initially zero
t0 = current output block
t1 = previous block
t2 = block before that

loop:
  ctrl = next byte
  sel[i] = (ctrl >> (2 * i)) & 3

  for each channel i:
    predict = 2 * history[t1][i] - history[t2][i]

    sel 0 or 1:
      history[t0][i] = predict

    sel 2:
      delta = signed int8
      history[t0][i] = predict + delta

    sel 3:
      value = int16 LE
      history[t0][i] = value
      history[t1][i] = value
      history[t2][i] = value

  output history[t0][0..3] as 4 x int16 LE = 8 bytes
  rotate: (t0, t1, t2) = (t2, t0, t1)
```

### Decompressed records

All records are 8 bytes. Coordinates and pressure are `uint16 LE`.

Common point:

```text
FF FF  xL xH  yL yH  pL pH
```

Lost points, older format:

```text
FF DD  ?? ?? ?? ??  nL nH
```

Lost points, newer format:

```text
DD DD  ?? ?? ?? ??  nL nH
```

Older path descriptor:

```text
FF EE  ?? ??  t0 t1 t2 t3
```

Newer path descriptor:

```text
FA flags  ts0 ts1 ts2 ts3 ts4 ts5  [8-byte pointer data]
```

Flags:

```text
bits 0..5 = pen type
bit 6     = new layer
bit 7     = 8-byte pointer data follows
```

Timestamp:

```text
UX48 = seconds LE32 * 1000 + milliseconds LE16
```

Stroke phase rules:

```text
pressure == 0                  -> HOVER
chunk end and not newStroke    -> END
not chunk end and newStroke    -> BEGIN
not chunk end and not newStroke-> MOVE
```

## 10. Real-time format

| Frame | Meaning |
|---|---|
| `A2 ...` | Start packet |
| `A3 02 <lost LE16>` | Lost points; timestamp += count * 5 ms |
| `A1 ...` | Point stream |

Point records are repeated 6-byte records:

```text
x uint16 LE, y uint16 LE, pressure uint16 LE
```

Nominal interval: 5 ms.

Markers:

- `0xEEFF` = timestamp descriptor
- `0xDDDD` = lost points
- `0xFFFF` = chunk end

## 11. Coordinates and orientation

### Max X / Max Y

The app queries the pad:

```text
NOTE_WIDTH  = parameter 3
NOTE_HEIGHT = parameter 4
```

Raw rectangle:

```text
RectF(0, 0, noteWidth, noteHeight)
```

Common/inferred values:

| Device class | Scale | A5 raw | A4 raw |
|---|---:|---|---|
| `VIPER` | 0.02 | `43200 x 29600` | `59400 x 43200` |
| `BARBERA` / `DISCOVERY` / others | 0.04 | `21600 x 14800` | `29700 x 21600` |

These are inferred from `persisNoteSize()` scale and 592x864 / 864x1188 DP note sizes. The pad-reported parameters are authoritative.

Observed on the Bamboo Slate A4 (`COLUMBIA_CONSUMER`):

```text
NOTE_WIDTH  = 29700
NOTE_HEIGHT = 21600
```

A downloaded Slate A4 file reported version `0x74623862` and decoded as 482 points / 2 strokes across 1.7 KB compressed.

### Raw-to-note transform

`SmartPadDeviceInfo.updateDataProcessorConfig()` applies:

```java
matrix.setRotate(90.0f);
matrix.postScale(fMin, fMin);
matrix.postTranslate(...);
```

No Y flip is applied.

Raw coordinate frame:

- top-left origin
- X right
- Y down

After the 90-degree rotation into the portrait note:

```text
raw (0,0)       -> note top-right
raw (maxX,0)    -> note bottom-right
raw (0,maxY)    -> note top-left
raw (maxX,maxY) -> note bottom-left
```

Ignoring centering margins:

```text
scale = min(noteWidthDP / maxY, noteHeightDP / maxX)
noteX = (maxY - rawY) * scale
noteY = rawX * scale
```

### Orientation

The pad does not report orientation. The app asks the user during pairing/settings and stores the choice in SharedPreferences key `deviceOrientation`.

`OrientationUtils` applies that note orientation during rendering/export.

## 12. Local storage

### Current storage: LevelDB diff-sync store

```text
/data/data/com.wacom.mate/files/com.wacom.cloud.db
```

Storage implementation:

- `CloudStorage`
- `CloudDB`
- `DataLocalPersistence` (native JNI LevelDB wrapper)
- `CloudManagerImpl`
- `DataProvider`

Note tree attributes:

- `nodeType`
- `creationDate`
- `lastModifiedDate`
- tags
- title
- page `transform`
- page `boundingBox`
- `dpi`
- `locale`
- width/height/orientation

Stroke payload:

- encoded with `InkEncoder.encodePath()`
- fields: points, size, stride, width, color, start/end T, blend mode, paint index, random seed

### Thumbnail/raster caches

```text
/data/data/com.wacom.mate/cache/notes/<base64(noteId)>_thumb.png
/data/data/com.wacom.mate/cache/notes/<base64(noteId)>_ras.png
```

Generated from strokes by `RasterCacheUtils`.

### Legacy storage

```text
/data/data/com.wacom.mate/databases/notes.db
/data/data/com.wacom.mate/files/notes/<id>_vec.vg
/data/data/com.wacom.mate/files/notes/<id>_ras.png
/data/data/com.wacom.mate/files/notes/<id>_thumb.png
/data/data/com.wacom.mate/files/raw/<id>.rsd
/data/data/com.wacom.mate/files/chunk/
```

Legacy SQLite table `note`:

```text
_id, sync_id, creation_date, order_start_index, order_end_index,
last_modified_date, flags, orientation, vectors_uri, raster_uri,
thumb_uri, width_dp, height_dp
```

`SQLPersistenceManager.Transaction` migrates old rows:

1. Read note row.
2. Deserialize `.vg` with `StrokeSerializer`.
3. Save note to LevelDB.
4. Delete old `.vg`, raster, thumb files.
5. Delete SQLite row.

Current code no longer writes `.vg`/`.rsd` for new notes.

### SharedPreferences

| File | Contents |
|---|---|
| `.pref` | app ID, migration flags, onboarding, thumbnail settings |
| `.pref.device` | device address/name/type, firmware, battery, last sync, dimensions, orientation, background sync |
| Inkspace account prefs | cloud account/token state |

## 13. Cloud behavior

### Sync

```text
WebSocket: wss://api-inkspace.wacom.com/sync
```

Local LevelDB is the source of truth. Unsynced changes stay queued.

If cloud is down:

- Local notes remain usable.
- BLE import remains usable.
- Library, editing, tags, and live mode remain usable.
- Sync retries every 15 seconds when network and sync preference allow it.
- Per-payload retry is throttled for 30 seconds.
- No local data is deleted.

### Text recognition / export

```text
GET https://api-inkspace.wacom.com/recognized
    ?nodeId0=<pageId>&nodeId1=<pageId>...
    &type=formatless|html|doc
    &locale=<language>
Authorization: Bearer <JWT>
```

The app sends page/node IDs, not PDFs.

The cloud returns:

- `formatless` -> text
- `html` -> HTML text
- `doc` -> document stream

Rights:

- `INK_TO_PLAIN_TEXT`
- `INK_TO_DOC`

### Text search

```text
GET https://api-inkspace.wacom.com/textsearch?searchStr=<encoded query>
Authorization: Bearer <JWT>
```

Response JSON:

```json
[
  {
    "documentId": "<page-id>",
    "text": "...matched <em>text</em>..."
  }
]
```

The app maps `documentId` to `note.getPageIdentifier()` and filters local notes.

Text search requires:

- active account
- `SEARCH_TEXT` right
- network
- notes synced to cloud

On HWR failure, the app retries 3 times at 1-second intervals, then shows an error dialog or cancels.

### Cloud-down behavior

| Feature | Cloud down |
|---|---|
| Local library | Works |
| BLE import | Works |
| Edit/split/merge/rotate/tags | Works |
| Local PDF/JPEG/PNG/WILL export | Works |
| SVG export | Works if account rights are cached |
| Text search | Fails |
| Export as text/doc | Fails after retries |
| Export language page | May open; HWR requests fail |
| Cloud login | Fails |
| Sync | Queued and retried |
| Data loss | None |

## 14. App flow and pages

### Start

```text
LauncherActivity
  |-- onboarding complete + EULA accepted -> LibraryActivity
  `-- otherwise -> IntroductionActivity
```

If onboarding is incomplete, the app stops `SmartpadService`, forgets the paired device, and shows the What's New promo.

### Onboarding pages

1. Terms of use
2. Connect device
3. Turn on pad
4. Pair pad
5. Confirm connection
6. Name device
7. Choose orientation
8. Sign up / log in
9. Finish

### Main screens

| Screen | Purpose |
|---|---|
| `LibraryActivity` | Note library, selection, tags, search, sync, live mode |
| `PreviewActivity` | Note preview, edit/split/export/share |
| `EditNoteActivity` | Layer/stroke editing, undo/redo, save |
| `SplitNoteActivity` | Split a note |
| `LiveModeActivity` | Real-time drawing |
| `TextSearchActivity` | Cloud handwriting search |
| `ExportAsTextActivity` | Cloud ink-to-text |
| `SettingsActivity` | App/device/cloud settings |
| `PairNewSparkActivity` | Pair new pad |
| `LibraryDialogActivity` | First-note, sync, migration, promo dialogs |
| Cloud `LoginActivity` | Wacom login |
| `PurchaseActivity` | Inkspace purchase flow |

### Settings pages

| Page | Configuration |
|---|---|
| Main | Your Device, Inkspace, About, Help, Tutorials, Accessories, Other Apps |
| Your Device | Device name, last sync, battery at last sync, firmware version/update, orientation, live mode, background sync, pair new device, unpair, migrate storage |
| Inkspace | Username, account plan, last sync, storage usage, enable sync, sync over cellular, export language, My Inkspace, manage account, log out, tutorials |
| Device Orientation | Portrait, landscape, reverse portrait, reverse landscape |
| Export Language | HWR language list |
| About | Version, terms/privacy, third-party licenses, Google Analytics, feedback |
| Accessories | Wacom accessory link |
| Other Apps | Bamboo Paper promo/download |
| Pair New Device | Re-run pairing |
| Live Mode | Enter/start live mode |
| Google Analytics | Enable/disable analytics |

### Library actions

- Create first note
- Select notes
- Delete
- Merge
- Rotate
- Tags
- Select all
- Search
- Tag manager
- Live mode
- Sync status
- Settings
- Tutorials
- Export/share

### Export formats

- PDF
- JPEG
- PNG
- SVG
- WILL
- Text
- DOC

SVG, text, and DOC are rights-gated. Text/DOC require cloud HWR.

## 15. Edit layer/stroke behavior

### Loading

`BaseNoteController` loads the full note:

```java
note = databaseManager.getNotesCollection().getNote(position);
note = databaseManager.loadFullNote(note);
```

### Rendering

`WillStrokeRenderer` uses Wacom Ink:

- `InkCanvas`
- `StrokeRenderer`
- `PressurePathBuilder` / `SpeedPathBuilder`
- `Intersector`
- `PathRenderingView`

Lower layers are rasterized; current/selected layers and strokes are vector-rendered.

### Tools

- Pen
- Eraser
- Selection/lasso
- Undo
- Redo
- Save

Gesture handlers:

- writing
- scale
- pan
- lasso selection
- zoom/pan transformations

### Layer operations

`LayerManipulator` supports:

- select layer
- add layer
- delete layer
- move/reorder layer
- merge with previous layer
- split layer
- copy layer
- paste layer
- lower/upper layer stroke lookup
- visible stroke range

### Stroke operations

- Lasso selection via `Intersector`
- Selection bounds and selection stroke
- Copy
- Cut
- Delete
- Paste
- Copy as new page
- Drag move
- Matrix transform (scale/rotate/translate)
- Paste creates transformed strokes with `StrokeBuilder.setTransformation()`

### Eraser

- Creates an eraser stroke
- Intersects it with existing strokes
- Fully covered strokes are removed
- Partially covered strokes are split with `StrokeUtils.splitStroke()`
- All changes are undoable operation chains

### Undo/redo

- `OperationManager`
- `OperationsChain`
- bounded undo/redo stack

Covers stroke add/remove/replace, layer add/remove/move/merge, paste, and eraser results.

### Save

On Save or `onPause()`:

```java
setDataToNote();
saveNote(cloudListener);
```

`setDataToNote()` replaces note layers with manipulated layers and updates `lastModifiedDate`.

`saveNote()`:

- invalidates cached thumbnails
- calls `DatabaseManager.saveNote()`
- writes to LevelDB
- queues cloud sync

## 16. Android compatibility issues and fixes

### Current problematic areas

| Area | Current code | Problem |
|---|---|---|
| Manifest | Legacy Bluetooth permissions only | Missing `BLUETOOTH_SCAN` / `BLUETOOTH_CONNECT` |
| Location | Only `ACCESS_COARSE_LOCATION` | BLE scan generally needs fine/precise location on Android 10+ |
| Location services | `BleDeviceScanner21` aborts if location off | Can be avoided with `neverForLocation` |
| Target SDK | 26 | Old target; modern Play requirements |
| GATT | GATT calls without modern permission checks | `SecurityException` on Android 12+ when targeting 31+ |
| Foreground service | No `foregroundServiceType` | Android 14+ failure when targeting 34 |
| Notifications | No `POST_NOTIFICATIONS` | Android 13+ notification permission |
| Legacy scanner | `BleDeviceScanner18` uses `startLeScan` | Remove if minSdk >= 21 |
| Direct adapter enable | `SmartPadScanner.setBluetoothEnabled()` | Prefer `ACTION_REQUEST_ENABLE` |

### Manifest fix

```xml
<uses-permission
    android:name="android.permission.BLUETOOTH"
    android:maxSdkVersion="30" />
<uses-permission
    android:name="android.permission.BLUETOOTH_ADMIN"
    android:maxSdkVersion="30" />
<uses-permission
    android:name="android.permission.ACCESS_FINE_LOCATION"
    android:maxSdkVersion="30" />

<uses-permission
    android:name="android.permission.BLUETOOTH_SCAN"
    android:usesPermissionFlags="neverForLocation" />
<uses-permission
    android:name="android.permission.BLUETOOTH_CONNECT" />

<uses-permission android:name="android.permission.FOREGROUND_SERVICE" />
<uses-permission
    android:name="android.permission.FOREGROUND_SERVICE_CONNECTED_DEVICE" />
<uses-permission android:name="android.permission.POST_NOTIFICATIONS" />
```

Service:

```xml
<service
    android:name=".service.SmartpadService"
    android:foregroundServiceType="connectedDevice" />
```

### Runtime permission fix

```text
API 31+:
  BLUETOOTH_SCAN
  BLUETOOTH_CONNECT
  POST_NOTIFICATIONS (API 33+)

API 29-30:
  ACCESS_FINE_LOCATION

API <= 28:
  ACCESS_COARSE_LOCATION or ACCESS_FINE_LOCATION
```

### Scanner fix

- On API 31+, remove the location-mode hard requirement when using `neverForLocation`.
- Wrap `startScan()` in a `SecurityException` handler.
- Use `ScanSettings.SCAN_MODE_LOW_LATENCY`.
- Filter by Wacom manufacturer data in `ScanFilter` if possible.
- Return a clear scan error when permission is missing.

### GATT fix

Check `BLUETOOTH_CONNECT` before:

- `getRemoteDevice`
- `connectGatt`
- `getServices`
- `getService`
- `writeCharacteristic`
- `setCharacteristicNotification`
- `writeDescriptor`
- `removeBond`

Handle `SecurityException` gracefully and surface a permission error.

### Service fix

- Add `foregroundServiceType="connectedDevice"`.
- Add `FOREGROUND_SERVICE_CONNECTED_DEVICE`.
- Request `POST_NOTIFICATIONS` on API 33+.
- Verify service restart behavior after process death.
- Use `START_STICKY` intentionally.

### General modernization

- Raise targetSdk to current.
- Replace legacy storage permissions with app-specific storage or MediaStore/SAF.
- Remove deprecated support library code.
- Add Android 12+ Bluetooth permission tests.
- Add Android 13+ notification tests.
- Add Android 14+ foreground service tests.
- Add Android 15+ background/BLE tests.

## 17. Security and legal notes

- Do not copy the hardcoded access-key string from `OkHttpCaller`.
- Do not copy Wacom firmware binaries into a new product.
- Do not copy proprietary UI assets, fonts, or text.
- Treat the Wacom cloud API as private and subject to change.
- Use this analysis only for lawful interoperability, migration, repair, or research.
- Verify Wacom terms of service before shipping a compatible client.
- Store tokens in encrypted storage, not plain SharedPreferences.

## 18. Test plan for the rebuild

### BLE

- Scan with location off using `neverForLocation`.
- Scan on Android 12, 13, 14, 15.
- Pair with each supported device family.
- Verify authorization first pairing and check-authorization on reconnect.
- Verify bond removal and reconnection.
- Verify auto-reconnect after pad power cycle.
- Verify background operation with foreground service.
- Verify permission denial and re-request flows.

### Protocol

- Parse all command/response frames.
- Verify ACK/NACK handling.
- Verify authorization and user confirmation.
- Verify file count/info/download/delete loop.
- Verify CRC32 success and failure.
- Verify mode switching realtime/file-transfer/ready.

### File format

- Decompress both file versions.
- Validate old/new path descriptors.
- Validate lost-point records.
- Validate point/stroke phase detection.
- Validate timestamps and 5 ms intervals.
- Fuzz malformed files and oversized files.
- Round-trip captured samples if available.

### Coordinates

- Verify raw maxX/maxY from pad params.
- Verify 90-degree transform.
- Verify orientation selection.
- Verify A5/A4 scaling.
- Verify pressure normalization for each device type.

### Storage

- Save/load note tree.
- Save strokes and decode with InkEncoder/InkDecoder.
- Generate thumbnails/rasters.
- Migrate legacy SQLite and `.vg` data.
- Test process death during save.
- Test unsynced changes with cloud offline.

### Cloud

- Sync while online.
- Queue while offline.
- Retry after server recovery.
- Text search.
- Export as text.
- Export as doc.
- Rights failure.
- Token expiry.
- HWR retry and error dialog.

### Editing

- Add/delete/move/merge/split/copy/paste layers.
- Select/copy/cut/delete/paste strokes.
- Eraser split behavior.
- Undo/redo.
- Save and reopen.
- Background save on pause.
- Concurrent cloud edit save.

## 19. Open questions

- Exact mapping of `DeviceType` enum to marketing product names.
- Exact A4 raw dimensions for the remaining device families; the Slate A4 `COLUMBIA_CONSUMER` case is known.
- Contents of bytes 4..15 in the newer recorded-file header.
- Whether the native LevelDB diff-sync format can be read without the original native library.
- Exact Wacom cloud HWR/DOC response contracts beyond the observed JSON fields.
- Full OAuth/Wacom ID login flow and token refresh behavior.
- Whether all legacy response tags are still used by current firmware.
- Runtime behavior of simultaneous BLE transfer and cloud sync.

## 20. Recommended first implementation milestones

1. Build a modern BLE scanner with correct permissions and Wacom advertisement detection.
2. Add a foreground service with `connectedDevice` type.
3. Implement command framing and authorization.
4. Implement device info and note-size parameter reads.
5. Implement mode switching and file transfer.
6. Implement decompression and point-record parsing.
7. Render notes locally with a modern Canvas/Compose renderer.
8. Implement local note storage and thumbnail generation.
9. Implement layer/stroke editing and undo/redo.
10. Add cloud sync and HWR as optional modules.
11. Keep Android app import/migration out of scope unless re-approved.
12. Add Android 12-15 compatibility tests.

## 21. Project design docs and SIM

The Windows rebuild is documented separately from this protocol reference.

- Design: `docs/design/0001-writing-pad-windows-design.md`
- POC plan and log: `docs/poc/0001-ble-import-poc.md`
- POC 0002 page continuation: `docs/poc/0002-page-continuation.md`
- POC 0003 live mode: `docs/poc/0003-live-mode.md`
- POC 0004 live session page: `docs/poc/0004-live-session-page.md`
- POC 0005 local page library: `docs/poc/0005-local-page-library.md`
- POC 0006 page metadata/tags/search: `docs/poc/0006-page-metadata-tags-search.md`
- POC 0007 page management: `docs/poc/0007-page-management.md`
- POC 0008 page editing v1: `docs/poc/0008-page-editing.md`
- POC 0009 export formats v1: `docs/poc/0009-export-formats.md`
- POC 0010 page merge: `docs/poc/0010-page-merge.md`
- POC 0011 connection status: `docs/poc/0011-connection-status.md`
- POC 0012 sync button: `docs/poc/0012-sync-button.md`
- POC 0013 live auto-save: `docs/poc/0013-live-autosave.md`
- POC 0014 auto reconnect: `docs/poc/0014-auto-reconnect.md`
- POC 0015 schema versioning: `docs/poc/0015-schema-versioning.md`
- POC 0016 page index: `docs/poc/0016-page-index.md`
- POC 0017 backup/restore: `docs/poc/0017-backup-restore.md`
- POC 0018 storage migration: `docs/poc/0018-storage-migration.md`
- POC 0019 live replay: `docs/poc/0019-live-replay.md`
- POC 0020 lasso selection: `docs/poc/0020-lasso-selection.md`
- POC 0021 library sorting: `docs/poc/0021-library-sorting.md`
- POC 0022 double-click open: `docs/poc/0022-double-click-open.md`
- POC 0023 notebook model: `docs/poc/0023-notebook-model.md`
- POC 0024 notebook library UI: `docs/poc/0024-notebook-library-ui.md`
- POC 0025 notebook backup: `docs/poc/0025-notebook-backup.md`
- POC 0026 editable page model: `docs/poc/0026-editable-page-model.md`
- POC 0027 in-place save: `docs/poc/0027-in-place-save.md`
- POC 0028 editor model integration: `docs/poc/0028-editor-model-integration.md`
- POC 0029 eraser: `docs/poc/0029-eraser.md`
- POC 0030 layer operations: `docs/poc/0030-layer-operations.md`
- POC 0031 selection transforms: `docs/poc/0031-selection-transforms.md`
- POC 0032 persistent undo: `docs/poc/0032-persistent-undo.md`
- POC 0033 point editing: `docs/poc/0033-point-editing.md`
- Enhancements backlog: `docs/enhancements.md`
- Test backlog: `docs/test-backlog.md`
- Development setup: `docs/dev-setup.md`
- ADR index: `docs/adr/README.md`
- ADR template: `docs/adr/template.md`
- SIM policy: `docs/sim/README.md`
- SIM template: `docs/sim/SIM-0000-template.md`
- SIM entries: `docs/sim/entries/`

### ADR rules

- One decision per ADR.
- Use `Proposed`, `Accepted`, `Superseded`, or `Rejected`.
- Do not rewrite accepted ADRs; supersede them with a new ADR.
- Link related design docs, SIM entries, and tests.

### SIM rules

SIM (Self-Improvement Memory) records only test-breaking changes and regression traps. It is not a PR changelog.

Before fixing a regression:

1. Search `docs/sim/entries/`.
2. Add or update a SIM entry if a test breaks.
3. Fix the root cause.
4. Add a regression test or guardrail.
5. Mark the entry `verified` only after the test passes.

Do not record secrets, tokens, note content, or personal data in SIM entries.
































