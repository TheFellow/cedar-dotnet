# 0feaf06 — Merge pull request #185 from strongdm/patjak/reject-invalid-decisions

- **Author:** Patrick Jakubowski <patrick.jakubowski@delinea.com>
- **Date:** 2026-10-19T11:44:27-07:00
- **Subject:** Merge pull request #185 from strongdm/patjak/reject-invalid-decisions — types: reject a Decision other than "allow" or "deny" in JSON

## Rationale

This is a merge commit (parents `cef9009`, `aa545cb`). Its diff against the
first parent is exactly the change from `aa545cb`. Upstream makes
`Decision.UnmarshalJSON` stricter: it accepts only `"allow"` and `"deny"` and
returns an error for anything else (`"Allow"`, `"DENY"`, `"permit"`, `""`,
`true`, `null`) without changing the receiver. The merge itself adds nothing.

`aa545cb` is already acknowledged in the ledger, and the reason is in
`semport/skipped/aa545cb.md`. That reason still applies:

- `src/Cedar.Core/Decision.cs` is still a plain `enum Decision { Allow, Deny }`.
  It has no `JsonConverter`, and nothing in `src/` turns a `Decision` into
  JSON or reads one back. So the lenient-decode bug has no C# counterpart.
- The conformance test helper `test/Cedar.Conformance/CorpusTestData.cs`
  (`ParseDecision`) already accepts only `"allow"` and `"deny"` and throws for
  anything else, which matches the new upstream behavior.

If a `Decision` JSON converter is added later, it must accept only `"allow"`
and `"deny"` and reject everything else.

## Files touched

- `types/authorize.go`
- `types/authorize_test.go`
