# POC 0002: Page continuation and merge

Status: Implemented (POC)  
Date: 2026-12-02  
Related: ADR-0008

## Objective

After importing a new pad segment, show the user:

- the result of merging it into the previous page
- the result of keeping it as a separate new page

The user chooses one. The app records the choice as a page/segment relationship
and preserves raw import provenance.

## Scope

- Treat every raw import as an `ImportSegment`.
- Default candidate page: the previous imported segment/page.
- Show two side-by-side Win2D previews:
  - **Merged**: candidate page segments + new segment
  - **Separate**: new segment only
- Buttons:
  - `Merge into previous page`
  - `Keep as new page`
- Persist page definitions under `%LOCALAPPDATA%\WritingPad\pages.json`.
- Preserve `sourceImportId` for every appended segment.
- Keep duplicate/overlapping strokes.

## Non-goals

- Full library UI
- Selecting any page from the library
- Live mode
- Undo/redo of merge in the first pass

## Data model

```text
ImportSegment
  id (sha256)
  rawPath
  receivedAt
  fileVersion
  pointCount
  strokeCount
  startTimestampMs
  endTimestampMs

PageDefinition
  id
  segmentIds (ordered)
  createdAt
  updatedAt
```

`pages.json` stores a list of `PageDefinition`.

## UI sketch

```text
+--------------------------------------------------------------+
| New import: 3533 bytes | 882 points | 14 strokes             |
+-----------------------------+--------------------------------+
| Merged into previous page   | Keep as separate page          |
| [Win2D preview]             | [Win2D preview]                |
+-----------------------------+--------------------------------+
| [Merge into previous page]          [Keep as new page]       |
+--------------------------------------------------------------+
```

## Acceptance criteria

- New segment is loaded and decoded.
- Previous segment/page is loaded and decoded.
- Both previews render without UI freeze.
- Merged preview contains both segment stroke sets.
- Separate preview contains only the new segment.
- Choosing merge creates/updates a page definition with both segment IDs.
- Choosing separate creates a page definition with only the new segment.
- Page definitions survive restart.
- Raw files are never modified.
- Duplicate strokes are kept.

## Test plan

- Unit test page/segment serialization.
- Unit test merge ordering and duplicate preservation.
- UI smoke test with two synthetic raw files.
- Real Slate test: write a partial page, press button, continue, import both,
  verify both previews and choices.

## Test log

### 2026-12-02 - two-part test

User wrote:

- "This is part 1" in a box
- "This is part 2" in a box
- a vertical divider between the two parts

Imported segments:

```text
part 1: f2ddf27e... 3009 bytes, 787 points, 13 strokes
part 2: e2f69c78... 3354 bytes, 863 points, 16 strokes
```

Exported previews:

```text
%LOCALAPPDATA%\WritingPad\exports\part1.png
%LOCALAPPDATA%\WritingPad\exports\part2.png
%LOCALAPPDATA%\WritingPad\exports\merged.png
```

The merged preview contains both writing blocks and the divider in the correct
relative positions. This confirms the segment composition/rendering path.

### 2026-12-02 - POC 0002 implemented

Implemented:

- side-by-side Win2D previews: merged page vs separate page
- `Merge into previous page` and `Keep as new page`
- `pages.json` persistence under `%LOCALAPPDATA%\WritingPad`
- segment provenance shown in the status line
- merge appends segment IDs in order; duplicates ignored
- keep creates a page with only the new segment
- 70 core tests passing

Verification:

```text
Merge result pages.json:
  page 040c78d9...
  segments: f2ddf27e... (part 1), e2f69c78... (part 2)

Keep result pages.json:
  page 58bac1b2...
  segments: e2f69c78... (part 2 only)
```

Exports:

```text
%LOCALAPPDATA%\WritingPad\exports\merged.png
%LOCALAPPDATA%\WritingPad\exports\separate.png
```

Deferred:

- selecting an arbitrary page from the library
- undo/redo of merge
- interactive overlay preview

## Next POC

After this POC, implement live mode (`ADR-0009`) using the same segment/page save
model.

