# b1be45e — Merge pull request #175 from strongdm/patjak/implicit-entity-uid-unmarshal

- **Author:** Patrick Jakubowski <patrick.jakubowski@delinea.com>
- **Date:** 2026-10-16
- **Subject:** Merge pull request #175 from strongdm/patjak/implicit-entity-uid-unmarshal — x/exp/schema: omit the type of an action parent that has none

## Rationale
This is a merge commit. Its parents are `9f242e9`, which was already processed, and `cead2a5`, the only commit on the PR branch. The diff from the first parent (`git show --first-parent b1be45e`) contains only the changes from `cead2a5`:

- `jsonActionParent.Type` changes its tag from `json:"type"` to `json:"type,omitempty"`.
- A new test, `TestMarshalActionParentWithoutType`, is added.

The merge has no conflict resolutions and makes no further edits.

`cead2a5` was reviewed and acknowledged earlier (see `semport/skipped/cead2a5.md`). The C# port already writes a parent with no type without a `"type"` key:

- `ParentRef.Type` is a nullable `EntityType?`.
- `JsonActionParentModel.Type` is `string?`.
- The serializer uses `JsonIgnoreCondition.WhenWritingNull` (`src/Cedar.Schema/Internal/SchemaJsonConverter.cs`).
- `UnmarshalJson_ActionMemberOfRoundTrips` in `test/Cedar.Schema.Tests/SchemaJsonTests.cs` already covers this behavior.

This merge adds nothing new, so there is nothing to port.

## Files touched
- `x/exp/schema/internal/json/json.go`
- `x/exp/schema/internal/json/json_test.go`
