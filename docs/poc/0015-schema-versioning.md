# POC 0015: JSON schema versioning

Status: Implemented (POC)  
Date: 2026-12-04  
Related: issue #25, ADR-0011

## Objective

Add an explicit schema version to persistent JSON documents so future structural
changes can be detected instead of being silently misread.

## Implemented

- Added `StorageSchema.CurrentVersion = 1`.
- `pages.json` now includes:
  ```json
  "SchemaVersion": 1
  ```
- Live-segment JSON now includes:
  ```json
  "SchemaVersion": 1
  ```
- Files written before this change, without `SchemaVersion`, default to version 1.
- Loading a document with a newer unsupported version throws
  `InvalidDataException`.
- Added tests for:
  - new files include version 1
  - old files without version still load
  - future version is rejected

## Not versioned

`live/last-session.json` remains a simple recovery point array. It is not a
durable note document; see POC 0013.

## Scope boundary

This does not define the future stroke JSON/JSONL schema. It only adds version
metadata and compatibility behavior to the current documents.

## Test

122 core tests pass.
