---
id: TASK-011
title: Column type constraints
status: In Progress
assignee: []
created_date: '2026-12-18T20:49:02Z'
updated_date: '2026-12-26T21:45:53Z'
labels: []
dependencies:
  - TASK-001
ordinal: 11000
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
When declaring a single-column-field (or a column within a relation field), allow the user to declare the datatype and nullability of the column.

Nullability as column type data. If column is nullable, missing value = null.  If column is not nullable, missing value = C# default value

This also will help inform sorting when the column must be sorted in-memory if this column is primary (and therefore part of the sorting keys).
<!-- SECTION:DESCRIPTION:END -->

## Definition of Done
<!-- DOD:BEGIN -->
- [ ] #1 build succeeds without warnings
- [ ] #2 automated test coverage of new functionality
- [ ] #3 automated tests pass
- [ ] #4 committed, pushed, PR created, reviewed, and merged
<!-- DOD:END -->
