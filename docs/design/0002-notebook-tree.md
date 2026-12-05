# Notebook tree design — issue #4

Status: Draft for review  
Date: 2026-12-04  
Related: issue #4, POC 0005, ADR-0011

## Goal

Group pages into notebooks, including sub-notebooks, while keeping a flat
All Pages view.

## Current model

Pages are stored in a flat list:

```json
{
  "SchemaVersion": 1,
  "Pages": [
    {
      "Id": "page-1",
      "SegmentIds": ["segment-a"],
      "Title": "Notes",
      "Tags": ["work"]
    }
  ]
}
```

There is no notebook entity or page ordering.

## Proposed model

```text
Notebook
  Id
  ParentNotebookId?       null for root notebooks
  Title
  CoverPath?
  SortOrder
  CreatedAt
  UpdatedAt

Page
  NotebookId?             null for ungrouped
  SortOrder
```

Sub-notebooks form a tree through `ParentNotebookId`.

Storage:

```text
notebooks.json            versioned notebook definitions
pages.json                pages + NotebookId + SortOrder
```

This requires a page schema version bump and migration. It does not require
SQLite.

## Decisions needed

Please answer inline in the PR review.

### 1. Nesting depth

- A. Arbitrary depth
- B. Maximum one sub-notebook level
- C. Root notebooks + one optional sub-notebook level only

Recommendation: **A**, with cycle prevention and a UI breadcrumb.

### 2. Page membership

- A. A page belongs to exactly one notebook or is ungrouped
- B. A page can appear in multiple notebooks

Recommendation: **A**. Multiple membership complicates sync and move semantics.

### 3. Ordering

- A. One mixed ordered list of pages and sub-notebooks per notebook
- B. Separate ordered lists: sub-notebooks first, then pages
- C. No manual order; sort by title/date only

Recommendation: **B** for a simpler first version.

### 4. Delete notebook behavior

When deleting a notebook that contains pages/sub-notebooks:

- A. Refuse unless empty
- B. Move all contents to the parent
- C. Move pages to All Pages / ungrouped, delete sub-notebooks recursively
- D. Delete everything recursively after confirmation

Recommendation: **B** by default, with an explicit “delete contents” option later.

### 5. Notebook export

- A. Export all pages recursively as a flat page set
- B. Export a ZIP preserving the notebook tree
- C. Export only the selected notebook’s direct pages

Recommendation: **B** long-term; **A** for the first implementation.

### 6. Names and covers

- Notebook names unique per parent? Recommend **yes**, case-insensitive.
- Cover image required? Recommend **optional**.
- Can a page be moved by drag/drop across notebooks? Recommend **yes** in UI phase.

### 7. Search behavior

- Searching from a notebook: search that notebook only, or include
  sub-notebooks?
- All Pages: always search everything.

Recommendation: notebook search includes descendants; show breadcrumbs in results.

## Migration

- Existing pages become ungrouped (`NotebookId = null`).
- Add `notebooks.json` with schema version.
- Bump `pages.json` schema version.
- Back up before migration.
- Migration is idempotent.

## Suggested PR split

- **#4a** notebook data model + migration
- **#4b** notebook create/rename/delete/move UI
- **#4c** sub-notebook tree, ordering, cycle prevention
- **#4d** recursive notebook export
- **#4e** notebook-aware search/tag counts

## Not included

- Cloud/shared notebooks.
- Permissions or multi-user collaboration.
- Android/legacy migration.
