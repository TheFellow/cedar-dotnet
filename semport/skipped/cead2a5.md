# cead2a5 — x/exp/schema: omit the type of an action parent that has none

- **Author:** Patrick Jakubowski <patrick.jakubowski@delinea.com>
- **Date:** 2026-10-16
- **Subject:** x/exp/schema: omit the type of an action parent that has none

## Rationale
In Go, `jsonActionParent.Type` was a plain `string` tagged `json:"type"`. An action parent with no type (for example, one built with `ast.ParentRefFromID("write")`) was written as `{"id":"write","type":""}`, and Rust Cedar rejects `""` as an entity type. The upstream fix changes the tag to `json:"type,omitempty"` and adds `TestMarshalActionParentWithoutType`.

The C# port already does this:

- `ParentRef` is `sealed record ParentRef(EntityType? Type, string Id)` (`src/Cedar.Schema/SchemaAst.cs:67`). A parent with no type has `Type == null`, not an empty string. The Cedar-text parser (`src/Cedar.Schema/Internal/SchemaParser.cs:486`, `:491`) and the JSON reader (`src/Cedar.Schema/Internal/SchemaJsonConverter.cs:259`) both produce `null` for parents that have no type.
- `JsonActionParentModel.Type` is `string?`, and it is filled from `parent.Type?.Value` (`SchemaJsonConverter.cs:164-168`).
- The serializer options use `DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull` (`SchemaJsonConverter.cs:465`). So a parent with no type is written as `{"id":"write"}`, which matches the new upstream output.
- An existing regression test already checks this: `UnmarshalJson_ActionMemberOfRoundTrips` (`test/Cedar.Schema.Tests/SchemaJsonTests.cs:476`) round-trips `"memberOf": [{ "id": "read" }]` and compares with `JsonNode.DeepEquals` (`SchemaTestData.JsonEqual`). That comparison would fail if a `"type"` key were emitted.

The C# code never had this bug, so there is nothing to port.

## Files touched
- `x/exp/schema/internal/json/json.go`
- `x/exp/schema/internal/json/json_test.go`
