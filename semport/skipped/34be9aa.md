# 34be9aa — Merge pull request #200 from strongdm/pevm/fuzz-roundtrip

- **Author:** Evan Vigil-McClanahan <evan.vigilmcclanahan@strongdm.com>
- **Date:** 2026-10-29T14:57:07-07:00
- **Subject:** Merge pull request #200 from strongdm/pevm/fuzz-roundtrip — "Add a new fuzz test and improve fuzz testing setup."

## Rationale

This is a GitHub merge commit (parents `d8f8609` and `99be420`). It adds no
changes of its own: `git diff-tree --cc 34be9aa` is empty, so there was no
conflict resolution. Its whole diff against the first parent comes from the
seven feature-branch commits it merges, and each of those already has a
ledger entry:

| Commit    | Subject                                                            | Ledger        |
|-----------|--------------------------------------------------------------------|---------------|
| `dbf165d` | internal/json: reject method-style extension calls w\o receiver    | implemented   |
| `9ad55c3` | internal/parser: parenthesize negated numbers when writing         | implemented   |
| `fe5a6ec` | internal/rust: accept U+FFFD in string literals                    | acknowledged  |
| `cd53863` | internal/parser: add a JSON to Cedar text roundtrip fuzz test      | implemented   |
| `d8ff0a1` | .github/workflows: cache the fuzz corpus between nightly runs      | acknowledged  |
| `e725b4f` | .github/workflows: open issue when nightly fuzz fails              | acknowledged  |
| `99be420` | .github/workflows: include failing fuzz inputs                     | acknowledged  |

The semantic changes (rejecting a method-style extension with no receiver in
JSON, parenthesizing negated long literals in the Cedar writer, and the
round-trip seed tests) have already been ported. Earlier reviews covered the
U+FFFD and CI/fuzz-tooling commits and recorded them as acknowledged. Nothing
new is left to port.

## Files touched (via merged commits)

- `.github/workflows/fuzz.yml`
- `internal/json/json_unmarshal.go`
- `internal/json/json_test.go`
- `internal/parser/cedar_marshal.go`
- `internal/parser/cedar_fuzz_test.go`
- `internal/parser/cedar_unmarshal_test.go`
- `internal/parser/policy_fuzz_test.go`
- `internal/parser/testdata/fuzz/FuzzPolicyJSONTextRoundtrip/*` (3 seed files)
- `internal/parser/testdata/...-policy0.json` (19 corpus seed files)
- `internal/rust/rust.go`
- `internal/rust/rust_test.go`
- `mise.toml`
- `scripts/fuzz-report.sh`
