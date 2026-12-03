# Self-Improvement Memory (SIM)

SIM is an append-only memory of **test-breaking changes and regression traps**.

It is not a PR diary and not a general changelog. Use ADRs for decisions and SIM for failures that taught us something.

## When to add a SIM entry

Add an entry when:

- a test fails unexpectedly
- a bug fix reveals a non-obvious invariant
- a platform/protocol change causes a regression
- a regression test needs to explain why it exists
- an agent or human makes the same mistake twice

Do not add an entry for:

- routine feature work
- cosmetic refactors
- dependency updates that do not break behavior
- decisions that belong in an ADR

## Required workflow

1. **Search first**
   ```text
   rg "area: protocol|area: ble|area: storage" docs/sim/entries
   rg "symptom:" docs/sim/entries
   ```
2. Reproduce the failure and capture the exact command/test.
3. Add or update an entry using `SIM-0000-template.md`.
4. Fix the root cause.
5. Add a regression test or guardrail.
6. Mark the entry `verified` only after the regression test passes.
7. Append; never rewrite history. Supersede old entries when behavior changes.

## Status lifecycle

```text
open -> investigating -> fixed -> verified
                         \-> superseded
```

## Entry format

File name:

```text
docs/sim/entries/SIM-YYYYMMDD-<short-slug>.md
```

Example:

```text
docs/sim/entries/SIM-20261202-ble-scan-permission.md
```

YAML front matter:

```yaml
---
id: SIM-YYYYMMDD-short-slug
date: YYYY-MM-DD
status: open
area: ble | protocol | storage | render | edit | export | ui | build
severity: low | medium | high | critical
related_adr: ADR-0000
related_commit: <sha or empty>
related_issue: <url or empty>
---
```

Required sections:

- Symptom
- Failing test / command
- Root cause
- Fix
- Guardrail
- Notes

See `SIM-0000-template.md`.

## Rules for agents

- Before fixing a regression, search `docs/sim/entries`.
- If the failure matches an existing entry, update its status/notes rather than creating a duplicate.
- If a fix changes an invariant, link the new regression test.
- Never record secrets, tokens, note content, or personal data.
- Keep entries short and factual.

## CI and review

Optional CI checks:

- regression test changed without a SIM entry
- SIM entry references a test that does not exist
- `verified` entry without a passing regression test

Review SIM entries at milestones and mark stale entries as `superseded`.

## Relationship to ADRs

- ADR: why we chose a design.
- SIM: what broke, why, and how we prevent it.
- Test: executable proof.
