# ADR-0006: Windows BLE transport

- Status: Accepted
- Date: 2026-12-02
- Owners: project team
- Related: ADR-0001, ADR-0002

## Context

The Android app uses Android BLE APIs and legacy permissions. The Windows rebuild needs reliable BLE scan, connect, service discovery, notification/indication handling, and serialized writes.

Windows BLE behavior differs from Android:

- pairing/bonding is OS-managed
- manufacturer data exposure varies
- permissions and Bluetooth capability are app-manifest concerns
- sleep/resume and adapter changes matter

## Decision

Define a platform-independent `BleTransport` interface and implement the Windows adapter with `Windows.Devices.Bluetooth` (WinRT).

The adapter must:

- filter/identify Wacom devices by manufacturer data when available
- fall back to name/address if manufacturer data is unavailable
- serialize GATT writes
- dispatch notifications/indications by characteristic UUID
- surface Bluetooth-off, permission, pairing, and adapter-missing errors
- reconnect with bounded backoff
- keep logging switchable and redact secrets

Packaging must include the required Bluetooth capability.

## Consequences

### Positive

- BLE implementation can be tested with a fake transport.
- Core protocol tests do not require Windows BLE.
- Future macOS/Linux adapters can be added.

### Negative / risks

- Windows advertisement data behavior must be verified with real hardware.
- BLE libraries differ in scan/filter capabilities.
- Pairing/rebond behavior cannot be copied directly from Android.

### Follow-ups

- Spike: scan for an actual Wacom pad and inspect advertisement data.
- Spike: connect, authorize, download one file.
- Test sleep/resume and adapter removal.
- Test reconnection after pad power cycle.

## Alternatives considered

### Direct WinRT calls throughout the app

Rejected: fast for Windows only, but couples core logic to Windows.

### Android-style BLE abstraction

Rejected: does not map cleanly to Windows pairing and advertisement behavior.

## Links

- `AGENTS.md` BLE sections
- Design: `docs/design/0001-writing-pad-windows-design.md`
