# f4be8dd — internal/testvalidate, x/exp: decode test fixtures with encoding/json/v2

- **Upstream commit:** f4be8ddf8c3c0342db13338550d8ddc74a87c5bd
- **Author:** Patrick Jakubowski <patrick.jakubowski@delinea.com>
- **Author date:** 2026-10-19T08:31:00-07:00
- **Commit date:** 2026-10-22T10:33:57-07:00

## Rationale

This commit changes Go test code only. It does not change library behavior. The three upstream test files stop using `encoding/json` and use `github.com/go-json-experiment/json` (encoding/json/v2) to decode the corpus manifests, expected results, and fixtures:

- `json.RawMessage` becomes `jsontext.Value` when the entities array is split into per-entity raw values.
- The validate corpus test now calls `entities.UnmarshalJSON(...)` directly instead of `json.Unmarshal(..., &entities)`. The decoding path is the same: `EntityMap`'s own unmarshaler.

None of this carries over to C#. The .NET port already decodes its fixtures with System.Text.Json, and it already loads `EntityMap` content through the same custom converter that production code uses. That makes this change Go-specific test plumbing, with nothing to port for semantics or tests. Fixture data and expected results are unchanged.

## Touched upstream files

- `internal/testvalidate/testvalidate_test.go`: import swap only
- `x/exp/schema/validate/corpus_test.go`: import swap; calls `EntityMap.UnmarshalJSON` directly
- `x/exp/types/corpus_test.go`: import swap; `json.RawMessage` → `jsontext.Value`
