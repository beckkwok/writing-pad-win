# ADR-0005: Self-Improvement Memory (SIM)

- Status: Accepted
- Date: 2026-12-02
- Owners: project team
- Related: `docs/sim/README.md`

## Context

The team wants to record changes that break tests and the guardrails added afterward, instead of writing a change log in every PR. The goal is fast recall of failure modes and prevention of repeat regressions.

ADRs capture design decisions. They are not a good place for every regression incident.

## Decision

Adopt **Self-Improvement Memory (SIM)** as an append-only memory of test-breaking changes and regression traps.

Location:

```text
docs/sim/README.md
docs/sim/SIM-0000-template.md
docs/sim/entries/SIM-YYYYMMDD-<slug>.md
```

Each entry records:

- ID, date, status
- area/component
- symptom and user impact
- failing test or command
- root cause
- fix
- guardrail added
- related ADR/commit/issue
- follow-ups

Rules:

1. Search SIM before fixing a regression.
2. Add a SIM entry whenever a test breaks.
3. Add or update a regression test before closing the entry.
4. Append; do not rewrite history.
5. Supersede entries instead of deleting them.
6. Do not use SIM as a routine feature changelog.

## Consequences

### Positive

- Failure knowledge is searchable and reusable.
- Every regression should leave a test guardrail.
- Agents and humans share the same memory format.
- Less duplication in PR descriptions.

### Negative / risks

- Requires discipline.
- Too many entries can become noise.
- Entries can go stale if not reviewed.

### Follow-ups

- Add the SIM lookup step to contributor instructions.
- Add a CI check that changed regression tests link to a SIM entry where appropriate.
- Review SIM entries at milestones.

## Alternatives considered

### PR descriptions only

Rejected: hard to search and lost over time.

### Issue tracker only

Useful, but not always available offline and not optimized for test-regression memory.

### Only ADRs

Rejected: ADRs are decisions, not incident memory.

## Links

- `docs/sim/README.md`
- `docs/sim/SIM-0000-template.md`
- Design: `docs/design/0001-writing-pad-windows-design.md`
