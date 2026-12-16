# ccae04d — Merge pull request #162 from ninadingole/fix-namespaced-action-parent

- **Author:** Patrick Jakubowski <patrick.jakubowski@delinea.com>
- **Date:** 2026-10-13T10:26:12-07:00
- **Subject:** Merge pull request #162 from ninadingole/fix-namespaced-action-parent — x/exp/schema/resolved: resolve unqualified action parents like Rust

## Rationale

This is a GitHub merge commit with no changes of its own. Its first parent
(`cda92d0`) is the merge base of the PR branch, and its tree is identical to the
second parent `d063a7b`: `git diff d063a7b ccae04d` is empty. The full diff
against the first parent is exactly the change from `d063a7b`
("x/exp/schema/resolved: resolve unqualified action parents like Rust").

`d063a7b` is already marked `implemented` in `semport/ledger.tsv`. It was ported in
cedar-dotnet commit `79d66c0` ("semport: implement d063a7b - resolve unqualified
action parents like Rust"), which updated `src/Cedar.Schema/SchemaResolver.cs`
and added coverage in `test/Cedar.Schema.Tests/SchemaResolverTests.cs`. Since the
merge adds nothing new, there is nothing left to port.

## Files touched

Touched relative to the first parent (all of these come from `d063a7b`):

- `x/exp/schema/resolved/resolve.go`
- `x/exp/schema/resolved/resolve_internal_test.go`
- `x/exp/schema/resolved/resolve_test.go`
