# ADR-0002: Stack selection

- Status: Accepted
- Date: 2026-12-02
- Owners: project team
- Related: ADR-0001, ADR-0006, design doc

## Context

The rebuild needs reliable Windows BLE, a high-quality stylus canvas, local storage, and a maintainable desktop UI.

Two main options were compared:

- .NET + WinUI 3 + Win2D
- Rust + Tauri 2 + HTML Canvas/WebGL/CanvasKit

Cross-platform reach is desirable, but it is secondary. The primary requirement is a usable Windows app with a good writing/editing experience.

## Decision

Use:

```text
.NET 10 LTS
+ WinUI 3 / Windows App SDK
+ Win2D (Direct2D) for the canvas
+ portable .NET core behind interfaces
```

UI portability is explicitly **not** a first-release requirement.

The portable core still owns protocol framing, authentication, file-transfer state, decompression, point parsing, coordinate transforms, note model, and validation. Windows-specific BLE, UI, filesystem, credentials, and packaging remain adapters.

## Rationale

- The official WinUI 3 C# templates require .NET 10 LTS; .NET 8 is out of the supported template range.
- Win2D/Direct2D gives the strongest native Windows canvas path.
- WinUI 3 exposes native pointer/stylus data: pressure, tilt, timestamps, and coalesced points.
- Native Windows BLE (`Windows.Devices.Bluetooth`) integrates directly with the chosen stack.
- MSIX is the natural packaging path; a portable build can be added separately.
- Usability and canvas quality matter more than early cross-platform parity.
- A portable core leaves the door open for a future Avalonia or other UI without rewriting protocol/storage logic.

## Consequences

### Positive

- Shortest path to a polished Windows-first canvas app.
- Best access to native stylus input and Direct2D rendering.
- Strong Windows BLE and packaging integration.
- Portable core remains testable without UI or hardware.

### Negative / risks

- The UI is Windows-only; other platforms require a new UI shell.
- Windows App SDK versioning and portable-build bootstrapping need validation.
- Win2D/SkiaSharp choice for specific rendering features should be confirmed with a spike.
- Cross-platform work is deferred and may become more expensive later.

### Follow-ups

- Spike: scan, connect, authorize, and download one file from the Bamboo Slate.
- Spike: Win2D canvas with pressure/tilt input and a large synthetic note.
- Confirm MSIX and portable packaging under Windows App SDK.
- Define portable core interfaces before implementing BLE/UI.
- Record any test-breaking platform issue in SIM.

## Canvas comparison used for the decision

| Area | .NET + WinUI 3 | Rust + Tauri 2 |
|---|---|---|
| Canvas engine | Win2D/Direct2D, optional SkiaSharp | HTML Canvas 2D, WebGL/WebGPU, CanvasKit |
| Stylus input | Native `PointerPoint` with pressure/tilt/coalesced points | Pointer Events; WebView2 fidelity must be validated |
| Latency | Best native path | Good, but crosses WebView2 |
| Large notes | `CanvasVirtualControl`, tiling, layer caches | OffscreenCanvas, tiling, WebGL/CanvasKit |
| Windows packaging | MSIX-first; portable needs bootstrapping | MSI/NSIS/portable first-class; MSIX extra work |
| Cross-platform UI | Windows-only | Desktop Windows/macOS/Linux |
| Main risk | Windows-only UI | Canvas/stylus fidelity and MSIX work |

## Alternatives considered

### Rust + Tauri 2

Rejected for now because native canvas/stylus fidelity and Windows usability are the top priority. Tauri remains a reasonable future option for a portable UI.

### C#/.NET + Avalonia + SkiaSharp

Deferred. It offers better desktop portability, but the UI and canvas path are less native on Windows. Could be reconsidered if cross-platform UI becomes a near-term goal.

### Kotlin Multiplatform + Compose Desktop

Rejected: weaker Windows BLE and less mature desktop canvas ecosystem for this use case.

### Flutter

Rejected: UI portability is good, but Windows BLE and native desktop integration are less mature.

### Electron + Node BLE

Rejected: Windows BLE behavior and packaging are fragile.

## Links

- Design: `docs/design/0001-writing-pad-windows-design.md`
- ADR-0006: Windows BLE transport
- SIM: `docs/sim/`
