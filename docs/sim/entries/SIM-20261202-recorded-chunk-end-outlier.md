---
id: SIM-20261202-recorded-chunk-end-outlier
date: 2026-12-02
status: verified
area: protocol
severity: medium
related_adr: ADR-0003
related_commit:
related_issue:
---

# SIM-20261202-recorded-chunk-end-outlier

## Symptom

The Win2D preview rendered the decoded page as a tiny scribble in a huge blank
area. Decoded point bounds were:

```text
x=23968..65535
y=12036..65535
```

A `65535,65535,65535` point was being treated as real content.

## Failing test / command

```text
dotnet run --project src/WritingPad.BleSpike/WritingPad.BleSpike.csproj -- decode <raw-file>
```

Output showed:

```text
outlier RecordedPoint { X = 65535, Y = 65535, Pressure = 65535, Phase = End ... }
```

## Root cause

The recorded-file chunk-end marker is `0xFFFF, 0xFFFF, 0xFFFF`. When an `END`
record was processed, the parser emitted the previous point but still stored
the sentinel values as `lastX/lastY/lastPressure`. A later `END` then emitted
the sentinel as a real point.

## Fix

- Do not update `lastX/lastY/lastPressure` when the phase is `END`.
- Skip an `END` record when there is no previous real point.

## Guardrail

- [x] Regression test added/updated
- [x] Fixture or fake transport added
- [x] Validation or assertion added
- [x] Documentation/ADR updated

Test reference:

```text
tests/WritingPad.Core.Tests/Recorded/RecordedPointParserTests.cs
Parse010202_DoesNotEmitChunkEndSentinelAsPoint
```

## Notes

The corrected decode bounds for the captured Slate A4 file are:

```text
x=23968..24807
y=12036..14367
```

The Win2D preview then rendered readable handwriting instead of a tiny dot.
