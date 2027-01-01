using System;
using System.IO;
using System.Linq;
using Cedar.Types;
using Xunit;

namespace Cedar.Schema.Tests;

public sealed class SchemaGuidedEntityParserTests
{
    [Theory]
    [InlineData("Profile")]
    [InlineData("Alias")]
    public void ParseEntityMap_ShapeCommonTypeReference_ParsesGuided(string shapeType)
    {
        SchemaDocument schema = SchemaDocument.UnmarshalJson($$$$"""
            {"":{
              "commonTypes":{
                "Profile":{"type":"Record","attributes":{"v":{"type":"Long"}}},
                "Alias":{"type":"Profile"}
              },
              "entityTypes":{"TestEntity":{"shape":{"type":"{{{{shapeType}}}}"}}},
              "actions":{}
            }}
            """);
        byte[] json = """[{"uid":{"type":"TestEntity","id":"e1"},"attrs":{"v":42},"parents":[]}]"""u8.ToArray();

        Entity entity = Assert.Single(SchemaGuidedEntityParser.ParseEntityMap(json, schema));

        Assert.Equal(new CedarLong(42), entity.Attributes[new CedarString("v")]);

        byte[] unknownAttributeJson = """[{"uid":{"type":"TestEntity","id":"e1"},"attrs":{"v":42,"extra":1},"parents":[]}]"""u8.ToArray();
        InvalidDataException exception = Assert.Throws<InvalidDataException>(() =>
            SchemaGuidedEntityParser.ParseEntityMap(unknownAttributeJson, schema));

        Assert.Contains("contains unknown attribute", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("NotARecord")]
    [InlineData("TestEntity")]
    public void ParseEntityMap_ShapeNonRecordReference_Throws(string shapeType)
    {
        SchemaDocument schema = SchemaDocument.UnmarshalJson($$$$"""
            {"":{
              "commonTypes":{"NotARecord":{"type":"String"}},
              "entityTypes":{"TestEntity":{"shape":{"type":"{{{{shapeType}}}}"}}},
              "actions":{}
            }}
            """);
        byte[] json = """[{"uid":{"type":"TestEntity","id":"e1"},"attrs":{},"parents":[]}]"""u8.ToArray();

        InvalidDataException exception = Assert.Throws<InvalidDataException>(() =>
            SchemaGuidedEntityParser.ParseEntityMap(json, schema));

        Assert.Contains("entity shape must resolve to a record type", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ParseEntityMap_StringAttribute_ParsesGuidedString()
    {
        Entity entity = ParseSingleEntity("\"hello\"", "{ \"type\": \"EntityOrCommon\", \"name\": \"String\" }");

        Assert.Equal(new CedarString("hello"), entity.Attributes[new CedarString("v")]);
    }

    [Fact]
    public void ParseEntityMap_LongAttribute_ParsesGuidedLong()
    {
        Entity entity = ParseSingleEntity("42", "{ \"type\": \"EntityOrCommon\", \"name\": \"Long\" }");

        Assert.Equal(new CedarLong(42), entity.Attributes[new CedarString("v")]);
    }

    [Fact]
    public void ParseEntityMap_BoolAttribute_ParsesGuidedBool()
    {
        Entity entity = ParseSingleEntity("true", "{ \"type\": \"EntityOrCommon\", \"name\": \"Boolean\" }");

        Assert.Equal(CedarBool.True, entity.Attributes[new CedarString("v")]);
    }

    [Fact]
    public void ParseEntityMap_EntityAttribute_ParsesEntityUid()
    {
        Entity entity = ParseSingleEntity("{\"type\":\"User\",\"id\":\"alice\"}", "{ \"type\": \"Entity\", \"name\": \"User\" }");

        Assert.Equal(new EntityUid(new EntityType("User"), new CedarString("alice")), entity.Attributes[new CedarString("v")]);
    }

    [Fact]
    public void ParseEntityMap_EntityAttributeExplicitPayloadMustBeRecord()
    {
        Assert.Throws<InvalidDataException>(() => ParseSingleEntity(
            "{\"__entity\":\"User::\\\"alice\\\"\"}",
            "{ \"type\": \"Entity\", \"name\": \"User\" }"));
    }

    [Fact]
    public void ParseEntityMap_EntityAttributeExplicitFormAllowsOuterExtraMembers()
    {
        Entity entity = ParseSingleEntity(
            "{\"__entity\":{\"type\":\"User\",\"id\":\"alice\"},\"note\":\"x\"}",
            "{ \"type\": \"Entity\", \"name\": \"User\" }");

        Assert.Equal(new EntityUid(new EntityType("User"), new CedarString("alice")), entity.Attributes[new CedarString("v")]);
    }

    [Fact]
    public void ParseEntityMap_EntityAttributeImplicitFormAllowsExtraMembers()
    {
        Entity entity = ParseSingleEntity(
            "{\"type\":\"User\",\"id\":\"alice\",\"extra\":1}",
            "{ \"type\": \"Entity\", \"name\": \"User\" }");

        Assert.Equal(new EntityUid(new EntityType("User"), new CedarString("alice")), entity.Attributes[new CedarString("v")]);
    }

    [Fact]
    public void ParseEntityMap_EntityAttributeFallsBackFromMalformedExplicitToImplicitForm()
    {
        Entity entity = ParseSingleEntity(
            "{\"__entity\":{\"type\":\"User\"},\"type\":\"User\",\"id\":\"alice\"}",
            "{ \"type\": \"Entity\", \"name\": \"User\" }");

        Assert.Equal(new EntityUid(new EntityType("User"), new CedarString("alice")), entity.Attributes[new CedarString("v")]);
    }

    [Fact]
    public void ParseEntityMap_EntityAttributeExplicitFormTakesPrecedence()
    {
        Entity entity = ParseSingleEntity(
            "{\"__entity\":{\"type\":\"User\",\"id\":\"alice\"},\"type\":\"User\",\"id\":\"bob\"}",
            "{ \"type\": \"Entity\", \"name\": \"User\" }");

        Assert.Equal(new EntityUid(new EntityType("User"), new CedarString("alice")), entity.Attributes[new CedarString("v")]);
    }

    [Fact]
    public void ParseEntityMap_SetOfStrings_ParsesGuidedSet()
    {
        Entity entity = ParseSingleEntity("[\"a\",\"b\"]", "{ \"type\": \"Set\", \"element\": { \"type\": \"EntityOrCommon\", \"name\": \"String\" } }");

        Assert.Equal(new CedarSet(new CedarString("a"), new CedarString("b")), entity.Attributes[new CedarString("v")]);
    }

    [Fact]
    public void ParseEntityMap_SetOfEntities_ParsesGuidedSet()
    {
        Entity entity = ParseSingleEntity("[{\"type\":\"User\",\"id\":\"alice\"}]", "{ \"type\": \"Set\", \"element\": { \"type\": \"Entity\", \"name\": \"User\" } }");

        Assert.Equal(
            new CedarSet(new EntityUid(new EntityType("User"), new CedarString("alice"))),
            entity.Attributes[new CedarString("v")]);
    }

    [Fact]
    public void ParseEntityMap_RecordAttribute_ParsesGuidedRecord()
    {
        Entity entity = ParseSingleEntity(
            "{\"name\":\"alice\",\"age\":30}",
            """
            {
              "type": "Record",
              "attributes": {
                "name": { "type": "EntityOrCommon", "name": "String" },
                "age": { "type": "EntityOrCommon", "name": "Long" }
              }
            }
            """);

        Assert.Equal(
            new CedarRecord(new RecordMap
            {
                [new CedarString("name")] = new CedarString("alice"),
                [new CedarString("age")] = new CedarLong(30)
            }),
            entity.Attributes[new CedarString("v")]);
    }

    [Fact]
    public void ParseEntityMap_RecordWithTypeAndId_ParsesRecordNotEntityUid()
    {
        Entity entity = ParseSingleEntity(
            "{\"type\":\"User\",\"id\":\"alice\"}",
            """
            {
              "type": "Record",
              "attributes": {
                "type": { "type": "EntityOrCommon", "name": "String" },
                "id": { "type": "EntityOrCommon", "name": "String" }
              }
            }
            """);

        ICedarData value = entity.Attributes[new CedarString("v")];
        CedarRecord record = Assert.IsType<CedarRecord>(value);

        Assert.Equal(new CedarString("User"), record[new CedarString("type")]);
        Assert.Equal(new CedarString("alice"), record[new CedarString("id")]);
    }

    [Fact]
    public void ParseEntityMap_RecordOptionalMissing_ParsesRecord()
    {
        Entity entity = ParseSingleEntity(
            "{\"name\":\"alice\"}",
            """
            {
              "type": "Record",
              "attributes": {
                "name": { "type": "EntityOrCommon", "name": "String" },
                "age": { "type": "EntityOrCommon", "name": "Long", "required": false }
              }
            }
            """);

        CedarRecord record = Assert.IsType<CedarRecord>(entity.Attributes[new CedarString("v")]);
        Assert.Equal(new CedarString("alice"), record[new CedarString("name")]);
        Assert.False(record.TryGetValue(new CedarString("age"), out _));
    }

    [Fact]
    public void ParseEntityMap_RecordMissingRequired_Throws()
    {
        InvalidDataException exception = Assert.Throws<InvalidDataException>(() => ParseSingleEntity(
            "{}",
            """
            {
              "type": "Record",
              "attributes": {
                "name": { "type": "EntityOrCommon", "name": "String" }
              }
            }
            """));

        Assert.Contains("missing required attribute 'name'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ParseEntityMap_RecordUnknownKey_Throws()
    {
        InvalidDataException exception = Assert.Throws<InvalidDataException>(() => ParseSingleEntity(
            "{\"name\":\"alice\",\"extra\":\"bad\"}",
            """
            {
              "type": "Record",
              "attributes": {
                "name": { "type": "EntityOrCommon", "name": "String" }
              }
            }
            """));

        Assert.Contains("unknown attribute 'extra'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ParseEntityMap_ExtensionDuration_ParsesGuidedExtension()
    {
        Entity entity = ParseSingleEntity(
            "{\"__extn\":{\"fn\":\"duration\",\"arg\":\"1h30m\"}}",
            "{ \"type\": \"Extension\", \"name\": \"duration\" }");

        Assert.Equal(CedarDuration.Parse("1h30m"), entity.Attributes[new CedarString("v")]);
    }

    [Fact]
    public void ParseEntityMap_ExtensionIpAddr_ParsesGuidedExtension()
    {
        Entity entity = ParseSingleEntity(
            "\"10.0.0.1\"",
            "{ \"type\": \"Extension\", \"name\": \"ipaddr\" }");

        Assert.Equal(CedarIpAddress.Parse("10.0.0.1"), entity.Attributes[new CedarString("v")]);
    }

    [Fact]
    public void ParseEntityMap_ExtensionDecimal_ParsesGuidedExtension()
    {
        Entity entity = ParseSingleEntity(
            "\"12.34\"",
            "{ \"type\": \"Extension\", \"name\": \"decimal\" }");

        Assert.Equal(CedarDecimal.Parse("12.34"), entity.Attributes[new CedarString("v")]);
    }

    [Fact]
    public void ParseEntityMap_ExtensionDatetime_ParsesGuidedExtension()
    {
        Entity entity = ParseSingleEntity(
            "\"2024-01-15T10:30:00Z\"",
            "{ \"type\": \"Extension\", \"name\": \"datetime\" }");

        Assert.Equal(CedarDatetime.Parse("2024-01-15T10:30:00Z"), entity.Attributes[new CedarString("v")]);
    }

    [Fact]
    public void ParseEntityMap_ExtensionIpAddr_ExtnObject_ParsesGuidedExtension()
    {
        Entity entity = ParseSingleEntity(
            "{\"__extn\":{\"fn\":\"ip\",\"arg\":\"10.0.0.1/24\"}}",
            "{ \"type\": \"Extension\", \"name\": \"ipaddr\" }");

        Assert.Equal(CedarIpAddress.Parse("10.0.0.1/24"), entity.Attributes[new CedarString("v")]);
    }

    [Fact]
    public void ParseEntityMap_ExtensionMismatchedFunction_Throws()
    {
        InvalidDataException exception = Assert.Throws<InvalidDataException>(() => ParseSingleEntity(
            "{\"__extn\":{\"fn\":\"decimal\",\"arg\":\"1.0\"}}",
            "{ \"type\": \"Extension\", \"name\": \"ipaddr\" }"));

        Assert.Contains("Expected extension function 'ip'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ParseEntityMap_IdenticalDuplicateEntity_SkipsDuplicate()
    {
        SchemaDocument schema = BuildSchema("{ \"type\": \"EntityOrCommon\", \"name\": \"String\" }");
        string entityJson =
            """
            [
              {"uid":{"type":"TestEntity","id":"e1"},"attrs":{"v":"hello"},"parents":[],"tags":{}},
              {"uid":{"type":"TestEntity","id":"e1"},"attrs":{"v":"hello"},"parents":[],"tags":{}}
            ]
            """;

        EntityMap map = SchemaGuidedEntityParser.ParseEntityMap(System.Text.Encoding.UTF8.GetBytes(entityJson), schema);

        Assert.Single(map);
    }

    [Fact]
    public void ParseEntityMap_DifferingDuplicateEntity_Throws()
    {
        SchemaDocument schema = BuildSchema("{ \"type\": \"EntityOrCommon\", \"name\": \"String\" }");
        string entityJson =
            """
            [
              {"uid":{"type":"TestEntity","id":"e1"},"attrs":{"v":"hello"},"parents":[],"tags":{}},
              {"uid":{"type":"TestEntity","id":"e1"},"attrs":{"v":"goodbye"},"parents":[],"tags":{}}
            ]
            """;

        InvalidDataException exception = Assert.Throws<InvalidDataException>(() =>
            SchemaGuidedEntityParser.ParseEntityMap(System.Text.Encoding.UTF8.GetBytes(entityJson), schema));

        Assert.Contains("Duplicate entity", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ParseEntityMap_TagType_UsesGuidedTagParsing()
    {
        SchemaDocument schema = BuildSchema(
            "{ \"type\": \"EntityOrCommon\", \"name\": \"String\" }",
            tagsTypeJson: "{ \"type\": \"Entity\", \"name\": \"User\" }");
        string entityJson =
            """
            [
              {
                "uid": {"type":"TestEntity","id":"e1"},
                "attrs": {"v":"hello"},
                "parents": [],
                "tags": {"owner": {"type":"User","id":"alice"}}
              }
            ]
            """;

        EntityMap map = SchemaGuidedEntityParser.ParseEntityMap(System.Text.Encoding.UTF8.GetBytes(entityJson), schema);
        Entity entity = Assert.Single(map);

        Assert.Equal(new EntityUid(new EntityType("User"), new CedarString("alice")), entity.Tags[new CedarString("owner")]);
    }

    [Fact]
    public void ParseEntityMap_UnknownEntityType_Throws()
    {
        SchemaDocument schema = BuildSchema("{ \"type\": \"EntityOrCommon\", \"name\": \"String\" }");
        string entityJson =
            "["
            + "{"
            + "\"uid\":{\"type\":\"OtherEntity\",\"id\":\"e1\"},"
            + "\"attrs\":{},"
            + "\"parents\":[],"
            + "\"tags\":{}"
            + "}"
            + "]";

        InvalidDataException exception = Assert.Throws<InvalidDataException>(() =>
            SchemaGuidedEntityParser.ParseEntityMap(System.Text.Encoding.UTF8.GetBytes(entityJson), schema));

        Assert.Contains("not found in schema", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ParseEntityMap_EnumEntityWithAttrs_Throws()
    {
        SchemaDocument schema = BuildSchemaWithEnum("Status", "active", "inactive");
        string entityWithAttrsJson =
            "["
            + "{"
            + "\"uid\":{\"type\":\"Status\",\"id\":\"active\"},"
            + "\"attrs\":{\"extra\":\"bad\"},"
            + "\"parents\":[],"
            + "\"tags\":{}"
            + "}"
            + "]";
        string entityWithTagsJson =
            "["
            + "{"
            + "\"uid\":{\"type\":\"Status\",\"id\":\"active\"},"
            + "\"attrs\":{},"
            + "\"parents\":[],"
            + "\"tags\":{\"owner\":\"alice\"}"
            + "}"
            + "]";

        InvalidDataException attrsException = Assert.Throws<InvalidDataException>(() =>
            SchemaGuidedEntityParser.ParseEntityMap(System.Text.Encoding.UTF8.GetBytes(entityWithAttrsJson), schema));
        InvalidDataException tagsException = Assert.Throws<InvalidDataException>(() =>
            SchemaGuidedEntityParser.ParseEntityMap(System.Text.Encoding.UTF8.GetBytes(entityWithTagsJson), schema));

        Assert.Contains("enum entities must not declare attributes", attrsException.Message, StringComparison.Ordinal);
        Assert.Contains("enum entities must not declare tags", tagsException.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ParseEntityMap_EnumEntityEmptyAttrsAndTags_Parses()
    {
        SchemaDocument schema = BuildSchemaWithEnum("Status", "active", "inactive");
        string entityJson =
            "["
            + "{"
            + "\"uid\":{\"type\":\"Status\",\"id\":\"active\"},"
            + "\"attrs\":{},"
            + "\"parents\":[],"
            + "\"tags\":{}"
            + "}"
            + "]";

        EntityMap map = SchemaGuidedEntityParser.ParseEntityMap(System.Text.Encoding.UTF8.GetBytes(entityJson), schema);
        Entity entity = Assert.Single(map);

        Assert.Empty(entity.Attributes);
        Assert.Empty(entity.Tags);
    }

    [Fact]
    public void ParseEntityMap_TagsNotAllowedBySchema_Throws()
    {
        SchemaDocument schema = BuildSchema("{ \"type\": \"EntityOrCommon\", \"name\": \"String\" }");
        string entityJson =
            "["
            + "{"
            + "\"uid\":{\"type\":\"TestEntity\",\"id\":\"e1\"},"
            + "\"attrs\":{\"v\":\"hello\"},"
            + "\"parents\":[],"
            + "\"tags\":{\"owner\":\"alice\"}"
            + "}"
            + "]";

        InvalidDataException exception = Assert.Throws<InvalidDataException>(() =>
            SchemaGuidedEntityParser.ParseEntityMap(System.Text.Encoding.UTF8.GetBytes(entityJson), schema));

        Assert.Contains("tags", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ParseEntityMap_TagsNotAllowedEmptyTags_Parses()
    {
        SchemaDocument schema = BuildSchema("{ \"type\": \"EntityOrCommon\", \"name\": \"String\" }");
        string entityJson =
            "["
            + "{"
            + "\"uid\":{\"type\":\"TestEntity\",\"id\":\"e1\"},"
            + "\"attrs\":{\"v\":\"hello\"},"
            + "\"parents\":[],"
            + "\"tags\":{}"
            + "}"
            + "]";

        EntityMap map = SchemaGuidedEntityParser.ParseEntityMap(System.Text.Encoding.UTF8.GetBytes(entityJson), schema);
        Entity entity = Assert.Single(map);

        Assert.Empty(entity.Tags);
    }

    private static Entity ParseSingleEntity(string valueJson, string attributeTypeJson)
    {
        SchemaDocument schema = BuildSchema(attributeTypeJson);
        string entityJson =
            "["
            + "{"
            + "\"uid\":{\"type\":\"TestEntity\",\"id\":\"e1\"},"
            + "\"attrs\":{\"v\":" + valueJson + "},"
            + "\"parents\":[],"
            + "\"tags\":{}"
            + "}"
            + "]";

        EntityMap map = SchemaGuidedEntityParser.ParseEntityMap(System.Text.Encoding.UTF8.GetBytes(entityJson), schema);
        return Assert.Single(map);
    }

    private static SchemaDocument BuildSchemaWithEnum(string enumName, params string[] members)
    {
        string enumMembersJson = string.Join(",\n            ", members.Select(static member => $"\"{member}\""));
        string schemaJson =
            "{\n"
            + "  \"\": {\n"
            + "    \"entityTypes\": {\n"
            + "      \"" + enumName + "\": {\n"
            + "        \"enum\": [\n"
            + "            " + enumMembersJson + "\n"
            + "        ]\n"
            + "      },\n"
            + "      \"User\": {}\n"
            + "    },\n"
            + "    \"actions\": {}\n"
            + "  }\n"
            + "}";

        return SchemaDocument.UnmarshalJson(schemaJson);
    }

    private static SchemaDocument BuildSchema(string attributeTypeJson, string? tagsTypeJson = null)
    {
        string tagsProperty = tagsTypeJson is null ? string.Empty : $",\n              \"tags\": {tagsTypeJson}";
        string schemaJson =
            "{\n"
            + "  \"\": {\n"
            + "    \"entityTypes\": {\n"
            + "      \"TestEntity\": {\n"
            + "        \"shape\": {\n"
            + "          \"type\": \"Record\",\n"
            + "          \"attributes\": {\n"
            + "            \"v\": " + attributeTypeJson + "\n"
            + "          }\n"
            + "        }" + tagsProperty + "\n"
            + "      },\n"
            + "      \"User\": {}\n"
            + "    },\n"
            + "    \"actions\": {}\n"
            + "  }\n"
            + "}";

        return SchemaDocument.UnmarshalJson(schemaJson);
    }
}
