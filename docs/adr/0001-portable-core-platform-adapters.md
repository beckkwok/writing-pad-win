# ADR-0001: Portable core with platform adapters

- Status: Accepted
- Date: 2026-12-02
- Owners: project team
- Related: `docs/design/0001-writing-pad-windows-design.md`

## Context

The target is Windows first, but the project may later run on other platforms. The Wacom pad protocol, parsing, note model, and editing operations are platform-independent. BLE transport, UI, file dialogs, credentials, and packaging are platform-specific.

Coupling protocol or storage code to WinRT, a UI toolkit, or a single BLE library would make future ports expensive and tests hardware-dependent.

## Decision

Split the application into:

1. A portable core for protocol, parsing, models, validation, coordinate transforms, and editing operations.
2. Narrow platform adapters for BLE, filesystem, credentials, UI, and packaging.
3. Optional providers for sync, handwriting recognition, and export.

The portable core must not import UI or OS-specific APIs.

## Consequences

### Positive

- Core tests can run on CI without a pad or Windows UI.
- Future platforms can reuse protocol/storage logic.
- BLE and UI libraries remain replaceable.
- Regressions are easier to isolate.

### Negative / risks

- More interfaces and wiring than a single-platform app.
- Adapter boundaries must be designed carefully.
- Some platform-specific behavior may be hard to abstract.

### Follow-ups

- Define core interfaces before writing the UI.
- Add a fake BLE transport for integration tests.
- Keep raw imports and parser fixtures in the core test suite.

## Alternatives considered

### Single Windows app with direct WinRT calls everywhere

Rejected: fast to start, but expensive to port and test.

### Android-style monolith

Rejected: repeats the coupling that makes the original app hard to maintain.

## Links

- Design: `docs/design/0001-writing-pad-windows-design.md`
- SIM: `docs/sim/`
