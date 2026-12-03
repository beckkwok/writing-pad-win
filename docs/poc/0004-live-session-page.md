# POC 0004: Save live session as a page

Status: Implemented (POC)  
Date: 2026-12-03  
Related: ADR-0008, ADR-0009, POC 0002, POC 0003

## Objective

Persist a completed live-mode session and make it visible to the page/segment
model used by page continuation.

## Implemented

- `LiveSegmentSerializer` in Core
  - JSON format: `Id`, `CreatedAt`, `Points`
- `LiveModePage` → **Save as page**
  - writes the segment to:
    ```text
    %LOCALAPPDATA%\WritingPad\live-segments\<sha256>.json
    ```
  - creates a `PageDefinition` in `pages.json`
- `MainPage` now loads live segments as well as recorded `.bin` segments
- Page continuation recognizes an already-saved live segment/page

## Test

Live session:

```text
points: 1172
segment: 74b6cdbb73c36e14679ba64b8b01bd35e049ed265a473a3ed5777960ca90cfbf
page:    651f10e2372145a38ecec2647ab1d336
```

After saving, reopening the main page showed:

```text
Latest segment 74b6cdbb is already in page 651f10e2 | 1172 points
```

## Deferred

- **Continue last session** — explicitly deferred as an enhancement
- automatic periodic live-session saving
- saving a live session through the merge/separate continuation prompt
- pressure/thickness settings

## Next

Continue remaining product POC work. Live mode is now usable for capture,
display, export, and page persistence.
