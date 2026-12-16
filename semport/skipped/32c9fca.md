# 32c9fca — Merge pull request #176 from strongdm/patjak/schema-json-validation

- **Subject:** Merge pull request #176 from strongdm/patjak/schema-json-validation — "x/exp/schema/internal: address several deficiencies in schema JSON encoding"
- **Author:** Patrick Jakubowski <patrick.jakubowski@delinea.com>
- **Date:** 2026-10-19T08:23:08-07:00
- **Parents:** b1be45e (first parent), 031d211 (PR head)

## Rationale

This is a GitHub merge commit and adds no changes of its own. The first parent
(b1be45e) is the merge base with the PR branch, and `git diff 031d211 32c9fca`
is empty, so the merged tree matches the PR head exactly. All of the PR's
semantic changes come from the three branch commits, which are already in the ledger:

- 6aa2631 — x/exp/schema: reject type members that don't belong to the type's kind (implemented)
- c46497c — x/exp/schema: require the schema members that Rust Cedar requires (implemented)
- 031d211 — x/exp/schema: validate enum entity types like Rust Cedar (implemented)

Because those commits are already ported, this merge has nothing left to port.

## Touched upstream files (cumulative, vs. first parent)

- x/exp/schema/internal/json/json.go
- x/exp/schema/internal/json/json_internal_test.go
- x/exp/schema/internal/parser/parser.go
- x/exp/schema/internal/parser/parser_test.go
