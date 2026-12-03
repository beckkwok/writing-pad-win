# POC 0009: Export formats v1

Status: Implemented (POC)  
Date: 2026-12-03  
Related: POC 0005, POC 0008

## Objective

Export one page as:

- PNG (bitmap)
- JPEG (bitmap)
- SVG (vector paths)
- PDF (single page)

## Implemented

- `SvgExporter` in Core
  - one `<path>` per extracted stroke
  - page-sized `21600 x 29700` SVG
  - white background, blue ink, round caps/joins
- `PdfWriter` in Core
  - minimal PDF 1.4 writer
  - embeds a compressed RGB image XObject
  - no external PDF dependency
- `PageRenderer.RenderPageToPdfAsync`
  - renders the page with Win2D
  - converts pixels to RGB
  - writes PDF via `PdfWriter`
- `PagePreviewPage` export buttons:
  - PNG
  - JPEG
  - SVG
  - PDF

## Test

Exported the live drawing page `651f10e2`:

```text
page-651f10e2.png   104778 bytes
page-651f10e2.jpg   146896 bytes
page-651f10e2.svg    15667 bytes
page-651f10e2.pdf   113108 bytes
```

85 core tests pass.

## Notes

- PDF output is currently a raster image embedded in a PDF page, not vector PDF.
- SVG is vector stroke data.
- Export directory:
  ```text
  %LOCALAPPDATA%\WritingPad\exports\
  ```

## Deferred

- WILL export
- vector PDF output
- export page size/background/margins
- batch export in multiple formats
- cloud HWR text/DOC export
