# POC 0042: Live Mode redesign

Status: Implemented (POC)  
Date: 2026-12-11  
Related: issues #54, #99

## Implemented

- State-aware single session button:
  - Start Live when idle
  - Stop Live while streaming/reconnecting
- Slate status pill in the header with connection light and address.
  - Flyout contains editable address, battery detail, Reconnect, and Clear Canvas.
- Unified Export drop-down with PNG/JPEG/SVG/PDF generated through the shared page renderer/SVG exporter.
- Save as page remains in the header.
- Canvas overlays:
  - bottom-left session telemetry pill
  - bottom-right zoom pill (`- / % / + / Fit`)
- Removed the global shell footer while Live Mode is active.
- Telemetry badge does not intercept canvas input.

## Not included

- Animated/pulsing status light.
- Live stroke editing/transform controls.
- Committed UI automation for the Live Mode interactions.

## Verification

- WinUI x64 build succeeds.
- 175 Core tests pass.
- Runtime check: Live Mode loads with status pill, Start Live, Save as page, Export menu, telemetry, zoom, and no global footer.
