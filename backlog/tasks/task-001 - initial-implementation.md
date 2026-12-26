---
id: TASK-001
title: initial implementation
status: Done
assignee:
  - '@pxtl-clod'
created_date: '2026-12-18T18:41:02Z'
updated_date: '2026-12-26T13:00:45Z'
labels: []
dependencies: []
type: feature
ordinal: 1000
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
deploy/export from SqlLite, no hierarchies or partitioning by data yet, single layer.  One file per table, sorted by PK.  Default implementing is a MERGE (or since sqlite doesn't support merge, a set of one of each of insert/update/delete)
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [ ] #1 dotnetstandard 2.0 cli tool using System.Commandline that reads a ybind file and can deploy/export from yaml ybds files data-tree to a sqlite database
<!-- AC:END -->

## Definition of Done
<!-- DOD:BEGIN -->
- [ ] build succeeds without warnings
- [ ] automated test coverage of new functionality
- [ ] automated tests pass
- [ ] committed, pushed, PR created, reviewed, and merged
<!-- DOD:END -->

## Implementation Plan

<!-- SECTION:PLAN:BEGIN -->
Scaffold yamlbaoth.slnx + src/YamlBaoth core (netstandard2.0, all logic), src/YamlBaoth.Cli (net10.0 exe, System.CommandLine 3.0.1, thin layer), tests/YamlBaoth.Tests (net10.0, xunit.v3 3.2.2 mtp-v2, FluentAssertions 7.2.2); all csproj import Standard.props, core overrides TFM to netstandard2.0. Core: strict ybind parser over YamlDotNet raw node graph (top: yamlbaoth-version, data-directory default '.', single-element layers list, database {provider:sqlite, connection-string, strategy:merge}); layer {name, tables}; table {table: schema.name, name override, do-insert/do-update/do-delete default true, fields}; field {column, name, is-primary, do-ignore}; unknown keys = error; PK = explicit is-primary fields, else first field ending 'id' (ordinal), else error; table name implicit from table's last '.'-segment, must be unique per layer. Data tree: one {name}.ybds.yaml per table at data-directory root, YAML list of row mappings (field-name -> scalar), strict PK sort (nulls, numerics, text, blobs), PK values required+non-null+unique. Deploy (merge strategy, single sqlite transaction): per table read ybds + DB rows, PK-set diff -> INSERT new / UPDATE changed (strict type+value compare, only ybind columns) / DELETE extra, gated by do-insert/do-update/do-delete; errors for missing table, missing column, missing/duplicate PK; dry-run computes and reports without writing. Export: SELECT ybind fields ORDER BY PK, rewrite ybds files. CLI: 'deploy' and 'export' commands, required --ybind, optional --connection-string, deploy --dry-run; exit 0/1 with stderr messages.
<!-- SECTION:PLAN:END -->
