# aa545cb — types: reject a Decision other than "allow" or "deny" in JSON

- **Author:** Patrick Jakubowski <patrick.jakubowski@delinea.com>
- **Date:** 2026-10-19T11:37:26-07:00
- **Subject:** types: reject a Decision other than "allow" or "deny" in JSON

## Rationale

Upstream tightens `Decision.UnmarshalJSON` in Go. Before, any input other than
`"allow"` became `Deny`. Now only `"allow"` and `"deny"` are accepted, and
anything else (`"Allow"`, `"permit"`, `""`, `true`, `null`) returns an error
without changing the receiver.

The C# port has nothing that matches this Go code:

- `src/Cedar.Core/Decision.cs` is a plain `enum Decision { Allow, Deny }`. It
  has no `JsonConverter` and no custom serialization. No code in `src/` turns a
  `Decision` into JSON or reads one back from JSON (`BatchResult` and
  `Authorization` only hold it as a value). So the lenient-decode bug has no C#
  counterpart.
- The only place that parses a decision string is the conformance test helper
  `test/Cedar.Conformance/CorpusTestData.cs` (`ParseDecision`). It already
  accepts exactly `"allow"` and `"deny"` and throws `InvalidDataException`
  for anything else, which matches the new upstream behavior.

If a JSON converter for `Decision` is added later, it should accept only
`"allow"` and `"deny"` and reject everything else, so it matches this upstream
behavior.

## Files touched

- `types/authorize.go`
- `types/authorize_test.go`
