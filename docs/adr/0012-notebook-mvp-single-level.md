# ADR-0012: Notebook MVP is single-level

Status: Accepted  
Date: 2026-12-07  
Related: issue #4, #38, #39, #40, ADR-0011

## Context

The notebook feature was originally scoped with sub-notebooks, notebook covers,
and notebook-level export. That expands the data model into a tree and creates
unclear export behavior, especially exporting multi/sub-notebooks to PDF.

For the first notebook release, the useful core is grouping pages into simple
root-level notebooks.

## Decision

The notebook MVP is single-level:

- Root notebooks only.
- A page belongs to zero or one notebook.
- Pages not in a notebook are ungrouped.
- Notebook title and sort order are persisted.
- All Pages shows everything; a notebook view filters by membership.
- Deleting a notebook keeps its pages and moves them to ungrouped.
- Notebook covers, sub-notebooks, and notebook export are deferred.

Storage:

```text
notebooks.json
  SchemaVersion
  Notebooks[]
    Id
    Title
    SortOrder
    PageIds[]
    CreatedAt
    UpdatedAt
```

Using `PageIds` avoids changing the page JSON schema for the MVP. One notebook
must not claim the same page as another; move operations remove the page from
the previous notebook first.

Deferred work:

- cover image: issue #38
- sub-notebook hierarchy: issue #39
- notebook export design: issue #40

## Consequences

### Positive

- Simple page membership and migration.
- No nested-tree/cycle complexity.
- No page schema bump.
- Clear “delete keeps pages” behavior.
- Easy to add sub-notebooks later with an explicit migration.

### Negative / risks

- Page ordering inside a notebook is initially limited to the notebook
  `PageIds` order or the library sort.
- Sub-notebook features will require a later model change.
- Notebook covers and export remain intentionally absent.

## Related

- `docs/design/0002-notebook-tree.md`
- `src/WritingPad.Core/Pages/PageStore.cs`
- issue #4
