# Architecture Decision Records

ADRs record decisions that shape the rebuild. They are not a PR log.

## Rules

- One decision per ADR.
- Use `Proposed`, `Accepted`, `Superseded`, or `Rejected`.
- Never rewrite an accepted ADR; create a new ADR and mark the old one superseded.
- Link related design docs, SIM entries, tests, and implementation modules.

## Index

| ADR | Title | Status |
|---|---|---|
| 0001 | Portable core with platform adapters | Accepted |
| 0002 | Stack selection | Proposed |
| 0003 | Local-first storage | Superseded by ADR-0011 |
| 0004 | Cloud and HWR redesign | Accepted |
| 0005 | Self-Improvement Memory | Accepted |
| 0006 | Windows BLE transport | Accepted |
| 0007 | Recorded-file enumeration is oldest-first and destructive | Accepted |
| 0008 | Page continuation and append import | Accepted |
| 0009 | Live mode real-time streaming | Accepted |
| 0010 | Live-session load result codes and error logging | Accepted |
| 0011 | File-based JSON/JSONL storage; SQLite deferred | Accepted |
| 0012 | Notebook MVP is single-level | Accepted |

## Template

Copy `template.md` to the next number.



