# POC 0048: Windows InkAnalyzer/OCR recognition spike

Status: Spike complete; manual verification done  
Date: 2026-12-17  
Related: issue #114, parent #113

## Goal

Validate Windows local recognition APIs against real pages before building the
recognition model, review UI, and export.

## Harness

Standalone console project:

```text
src/WritingPad.InkSpike
```

Run against the `Problem statement` page:

```powershell
dotnet run --project src/WritingPad.InkSpike -- --page "Problem statement"
```

Ink only:

```powershell
dotnet run --project src/WritingPad.InkSpike -- --page "Problem statement" --mode ink
```

OCR only:

```powershell
dotnet run --project src/WritingPad.InkSpike -- --page "Problem statement" --mode ocr --ocr-width 1600
```

Direct handwriting recognizer with an explicit recognizer:

```powershell
dotnet run --project src/WritingPad.InkSpike -- --page "Test Chinese only" --mode recognizer --recognizer "中文"
```

Options:

- `--page` — title fragment or page ID (default: `Problem statement`)
- `--repo` — repository root override
- `--mode ink|ocr|both|recognizer`
- `--recognizer <name-fragment>` — selects the `InkRecognizerContainer` recognizer for `recognizer` mode
- `--stroke-kind auto|writing|drawing` — calls `InkAnalyzer.SetStrokeDataKind`
- `--ignore-pressure true|false` — `InkDrawingAttributes.IgnorePressure`
- `--fit-to-curve true|false` — `InkDrawingAttributes.FitToCurve`
- `--pen-size <number>` — `InkDrawingAttributes.Size`
- `--units-per-dip <number>` — note units per Ink API DIP (default: 30)
- `--include-hidden true|false`
- `--ocr-language <tag>` — OCR language (default: `en-US`)
- `--ocr-width <pixels>` — rendered OCR image width (default: 1600)
- `--svg true|false` — writes an SVG overlay for visual position verification
- `--out <path>` — output directory

Outputs go to `<repository-root>/exports/recognition-spike/` by default:

- `<pageId>.json` — full timings, lines, words, shapes, bounds, and OCR output
- `<pageId>.svg` — source ink plus recognition boxes/text for visual verification

## Machine APIs observed

- Handwriting recognizers: English (India, US, UK, Australia, Canada) and Chinese (Traditional)
- OCR languages: `en-GB`, `en-US`, `ja`, `zh-Hant-HK`
- `OcrEngine.MaxImageDimension`: 10000

## Findings summary

### 1. English whole-page recognition works, but is approximate

`Problem statement`: 1 layer, 410 strokes, 26,823 points.

- InkStroke conversion: ~127 ms
- `InkAnalyzer` analysis: ~1142 ms
- Result: 14 lines, 105 words, 8 generic `Drawing` nodes, 0 conversion errors
- Recognition is usable for derived text/layout prototypes, but raw accuracy has errors
  (for example `vieleo sysskill systemtach`). User editing is required.

### 2. Text decoration/formatting is not detected

- `InkAnalyzer` returns text and line/word boxes, not underline or strikethrough metadata.
- Underline/strikethrough strokes are reported as generic `InkDrawing` nodes.
- Supporting underline/strikethrough requires custom geometry post-processing
  against text boxes; it is not provided by the Windows API.

### 3. Chinese requires an explicit language-specific recognizer

`Test Chinese only`: 1 layer, 56 strokes, 2,492 points.

- `InkAnalyzer` auto: conversion ~27 ms, analysis ~582 ms; 1 line, 2 words, 0 shapes.
  Text was `#$$5*1, 7,3]){++3)=[**}&]` (English/default output, not Chinese).
- `InkAnalyzer` forced writing: conversion ~29 ms, analysis ~557 ms; same wrong line.
- `InkRecognizerContainer.SetDefaultRecognizer` with the Chinese recognizer did **not**
  change `InkAnalyzer` output.
- `InkRecognizerContainer` with `Microsoft 中文(繁體)手寫辨識器`:
  conversion ~29 ms, recognition ~158 ms; 1 word, box `[1755,19832 11981x1372]`;
  top candidate `平常的心,不成也學到來西向到幻` plus alternates.
- User verification: the original text is `平常的心,不成也學到來西向前行`;
  only 2 ending words were wrong (`到幻` vs `前行`). Quality is acceptable
  with editing, and explicit Chinese recognizer selection is validated.
- `Windows.Media.Ocr` (`zh-Hant-HK`): render ~8 ms, OCR ~74 ms, 0 lines.
- `ApplicationLanguages.PrimaryLanguageOverride` throws `InvalidOperationException`
  in the unpackaged console app.

`InkAnalyzer` has no public language parameter. For Chinese, use an explicit
`InkRecognizerContainer` language choice (or a hybrid: recognizer for text +
`InkAnalyzer` for shape/layout), or limit V1 text recognition to the system/default
language and document the limitation.

### 4. Mixed Chinese + shape content performs poorly; focus areas are recommended

`Test mixed`: 1 layer, 62 strokes, 2,893 points.

- `InkAnalyzer` auto: conversion ~21 ms, analysis ~482 ms; 2 lines, 3 words,
  5 shapes (1 `Ellipse`, 4 generic `Drawing`); text unusable.
- Forced writing: 5 lines, 6 words, 0 shapes; text still unusable.
- Direct Chinese recognizer mode: conversion ~24 ms, recognition ~92 ms;
  1 word covering nearly the whole page; candidates `巒m | 巒鬣 | 巒w | 巒昵 | 巒旅`.
- OCR (`zh-Hant-HK`): render ~10 ms, OCR ~74 ms, 0 lines.

Conclusion: Chinese+shape mixed content is unreliable on a whole page. A
user-defined focus area/stroke selection is a robust approach:

- text-only region -> explicit-language recognizer (e.g. Chinese)
- shape-only region -> `InkAnalyzer` drawing mode
- whole page -> best effort only

### 5. Basic shape detection works; arrows/lines are generic drawings

`Test Shape`: 1 layer, 38 strokes, 3,510 points.

Auto (`--stroke-kind auto`):

- InkStroke conversion: ~24 ms
- `InkAnalyzer` analysis: ~448 ms
- Shapes: 10 total
  - **3 `Square`** — the three drawn boxes
  - 7 generic `Drawing` nodes — includes the two arrows and line
- Bonus text: 5 lines / 5 words: `£`, `BWA`, `VLOG`, `with`, `mina`

Forced drawing (`--stroke-kind drawing`):

- Conversion ~23 ms; analysis ~29 ms
- 23 fragmented shapes; 2 `Square`, 1 `Hexagon`, 1 `Trapezoid`, plus generic drawings
- 0 text; fragmented and less reliable

Limits:

- `InkAnalysisDrawingKind` supports only basic geometry: circle, ellipse,
  triangle variants, quadrilateral, rectangle, square, diamond, trapezoid,
  parallelogram, pentagon, hexagon.
- There is no Arrow shape kind; arrows and lines are generic `Drawing`.
- Basic shape detection is viable for isolated shapes; complex diagrams need
  custom handling.
- Auto mode is better for mixed pages because it preserves text detection.

### 6. Shape results can be exported as scalable SVG

Yes. Recognized shapes can be emitted as SVG vector primitives using page
coordinates as the `viewBox`:

| Recognized result | SVG representation |
|---|---|
| Square / Rectangle | `<rect>` |
| Circle / Ellipse | `<circle>` / `<ellipse>` |
| Triangle / pentagon / hexagon / etc. | `<polygon>` or `<path>` |
| Generic `Drawing`, arrow, line | `<path>` / `<polyline>` from source stroke points |
| Recognized text | `<text>` at the bounding box, or paths for exact rendering |
| Rotation | rotated bounding box/transform |

Export design:

- Keep original ink strokes as the source of truth; SVG is a derived export.
- Offer modes:
  - **Ink SVG** — exact original strokes
  - **Recognized SVG** — clean vector shapes + text, generic drawings as paths
  - **Overlay SVG** — ink + recognized outlines
- Arrows/lines can stay generic paths, or use a custom lightweight
  arrow/line classifier later.
- `<text>` scales but depends on installed fonts; converting text to paths
  preserves appearance but loses editability.

## Configuration findings

| Variant | Observed result |
|---|---|
| `--stroke-kind writing` | 19 lines, 113 words, 0 shapes on `Problem statement`; removes drawings but splits lines and adds noise |
| `--stroke-kind drawing` | Fast but fragmented shapes; not useful for text; misclassifies some boxes |
| `--ignore-pressure true` | Same result as default on `Problem statement` |
| `--fit-to-curve false --pen-size 8` | Same result as default on `Problem statement` |
| `--units-per-dip 15` | Similar results; slight line-splitting/word differences |
| `--recognizer` (`recognizer` mode) | Required to get Chinese; `InkAnalyzer` ignores it |

`InkAnalyzer` has no public language parameter. `InkRecognizerContainer.GetRecognizers()`
lists installed handwriters; `SetDefaultRecognizer` affects direct
`InkRecognizerContainer` recognition but not `InkAnalyzer`.

## Observations — `Windows.Media.Ocr`

- `Problem statement` en-US at 1600px: render ~92 ms, OCR ~128 ms, 0 lines.
- `Problem statement` en-US at 3200px: render ~424 ms, OCR ~518 ms, 0 lines.
- `Test mixed` zh-Hant-HK: render ~10 ms, OCR ~74 ms, 0 lines.
- No shape recognition.
- Language packs must be installed.

Current decision: do not use `Windows.Media.Ocr` as the primary handwriting
path; keep it as a possible future printed-image fallback.

## Result artifacts

Example outputs:

```text
%LOCALAPPDATA%\WritingPad\exports\recognition-spike\ef29af55752144548da5611dbb48a9b5.svg
%LOCALAPPDATA%\WritingPad\exports\recognition-spike\1bff44cc8c7e4f7aa66cafcbea5dbb58.svg
%LOCALAPPDATA%\WritingPad\exports\recognition-spike\c9ff6f87a4a14887baff2f2ee7ae1839.svg
```

SVG overlays show original ink, red recognized text boxes/text, green shape
boxes, and orange dashed OCR boxes. JSON files contain full timings and bounds.

## Recommendations

1. Proceed with `InkAnalyzer` as the primary provider for **English text and basic shapes** in auto mode.
2. Do not use `Windows.Media.Ocr` as the primary handwriting path.
3. Add an explicit language selection path for non-English text; use `InkRecognizerContainer` or a hybrid approach for Chinese.
4. Support user-selected focus regions/strokes for mixed Chinese+shape content, with text-only and shape-only analysis modes.
5. Keep basic shape support scoped to isolated basic geometry; add custom arrow/line handling later if needed.
6. Export recognized shapes as scalable SVG with `viewBox` in page coordinates; keep original ink as the canonical source.
7. Defer underline/strikethrough formatting detection unless custom geometry heuristics are added.
