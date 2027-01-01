using System.Collections.Generic;
using Cedar.Types;
using Xunit;

namespace Cedar.Schema.Tests;

public sealed class SchemaValidatorEntityTests
{
    [Fact]
    public void ValidateEntity_AcceptsRegularEntity()
    {
        SchemaValidator validator = CreateValidator(
            """
            entity User {
                name: String,
            };
            """);

        Entity entity = new(
            new EntityUid(new EntityType("User"), new CedarString("alice")),
            new EntityUidSet(),
            new CedarRecord(new Dictionary<CedarString, ICedarData> { [new CedarString("name")] = new CedarString("Alice") }),
            new CedarRecord());

        ValidationResult result = validator.ValidateEntity(entity);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void ValidateEntity_RejectsMissingRequiredAttribute()
    {
        SchemaValidator validator = CreateValidator(
            """
            entity User {
                name: String,
            };
            """);

        Entity entity = new(
            new EntityUid(new EntityType("User"), new CedarString("alice")),
            new EntityUidSet(),
            new CedarRecord(),
            new CedarRecord());

        ValidationResult result = validator.ValidateEntity(entity);

        Assert.False(result.IsValid);
        Assert.Contains("missing required attribute", result.Errors[0]);
    }

    [Fact]
    public void ValidateEntity_ValidatesActionParentClosure()
    {
        SchemaValidator validator = CreateValidator(
            """
            action view;
            action edit in [view];
            action admin in [edit];
            """);

        Entity entity = new(
            new EntityUid(new EntityType("Action"), new CedarString("admin")),
            new EntityUidSet(
            [
                new EntityUid(new EntityType("Action"), new CedarString("edit")),
                new EntityUid(new EntityType("Action"), new CedarString("view"))
            ]),
            new CedarRecord(),
            new CedarRecord());

        ValidationResult result = validator.ValidateEntity(entity);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void ValidateEntity_RejectsActionWithUnexpectedParent()
    {
        SchemaValidator validator = CreateValidator(
            """
            action view;
            action edit in [view];
            """);

        Entity entity = CreateEntity(
            "Action",
            "edit",
            parents: [Uid("Action", "ghost")]);

        ValidationResult result = validator.ValidateEntity(entity);

        Assert.False(result.IsValid);
        Assert.Contains("has unexpected parent", result.Errors[0]);
        Assert.Contains("ghost", result.Errors[0]);
    }

    [Fact]
    public void ValidateEntity_RejectsActionMissingExpectedParent()
    {
        SchemaValidator validator = CreateValidator(
            """
            action view;
            action edit in [view];
            """);

        Entity entity = CreateEntity("Action", "edit");

        ValidationResult result = validator.ValidateEntity(entity);

        Assert.False(result.IsValid);
        Assert.Contains("missing expected parent", result.Errors[0]);
        Assert.Contains("view", result.Errors[0]);
    }

    [Fact]
    public void ValidateEntity_RejectsActionEntityWithAttributes()
    {
        SchemaValidator validator = CreateValidator("action view;");

        Entity entity = CreateEntity(
            "Action",
            "view",
            attributes: Record(("name", new CedarString("value"))));

        ValidationResult result = validator.ValidateEntity(entity);

        Assert.False(result.IsValid);
        Assert.Contains("should not have attributes", result.Errors[0]);
    }

    [Fact]
    public void ValidateEntity_RejectsActionEntityWithTags()
    {
        SchemaValidator validator = CreateValidator("action view;");

        Entity entity = CreateEntity(
            "Action",
            "view",
            tags: Record(("env", new CedarString("prod"))));

        ValidationResult result = validator.ValidateEntity(entity);

        Assert.False(result.IsValid);
        Assert.Contains("should not have tags", result.Errors[0]);
    }

    [Fact]
    public void ValidateEntity_RejectsEntityWithTagsWhenSchemaForbidsTags()
    {
        SchemaValidator validator = CreateValidator(
            """
            entity User {
                name: String,
            };
            """);

        Entity entity = CreateEntity(
            "User",
            "alice",
            attributes: Record(("name", new CedarString("Alice"))),
            tags: Record(("env", new CedarString("prod"))));

        ValidationResult result = validator.ValidateEntity(entity);

        Assert.False(result.IsValid);
        Assert.Equal("[deser] entity type \"User\" does not allow tags", result.Errors[0]);
    }

    [Fact]
    public void ValidateEntity_AcceptsEntityWithValidTags()
    {
        SchemaValidator validator = CreateValidator(
            """
            entity User {
                name: String,
            } tags Long;
            """);

        Entity entity = CreateEntity(
            "User",
            "alice",
            attributes: Record(("name", new CedarString("Alice"))),
            tags: Record(("level", new CedarLong(3))));

        ValidationResult result = validator.ValidateEntity(entity);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void ValidateEntity_RejectsEntityWithWrongTagValueType()
    {
        SchemaValidator validator = CreateValidator(
            """
            entity User {
                name: String,
            } tags Long;
            """);

        Entity entity = CreateEntity(
            "User",
            "alice",
            attributes: Record(("name", new CedarString("Alice"))),
            tags: Record(("level", new CedarString("three"))));

        ValidationResult result = validator.ValidateEntity(entity);

        Assert.False(result.IsValid);
        Assert.Equal("expected Long, got CedarString", result.Errors[0]);
    }

    [Fact]
    public void ValidateEntity_RejectsInvalidParentType()
    {
        SchemaValidator validator = CreateValidator(
            """
            entity Group;
            entity User in [Group] {
                name: String,
            };
            """);

        Entity entity = CreateEntity(
            "User",
            "alice",
            parents: [Uid("Photo", "p1")],
            attributes: Record(("name", new CedarString("Alice"))));

        ValidationResult result = validator.ValidateEntity(entity);

        Assert.False(result.IsValid);
        Assert.Contains("invalid parent type \"Photo\"", result.Errors[0]);
    }

    [Fact]
    public void ValidateEntity_AcceptsEnumEntityType()
    {
        SchemaValidator validator = CreateValidator("""entity Role enum ["admin", "user"];""");

        Entity entity = CreateEntity("Role", "admin");

        ValidationResult result = validator.ValidateEntity(entity);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void ValidateEntity_RejectsAttributesOnEnumEntity()
    {
        SchemaValidator validator = CreateValidator(SchemaTestData.LoadFixture("entity_enum_invalid.cedarschema"));
        Entity entity = CreateEntity("Plan", "attribute", attributes: Record(("level", new CedarLong(1))));

        ValidationResult result = validator.ValidateEntity(entity);

        Assert.False(result.IsValid);
        Assert.Equal("[deser] unexpected attribute \"level\"", Assert.Single(result.Errors));

        ValidationResult summary = validator.ValidateEntities(new EntityMap([entity]));

        Assert.False(summary.IsValid);
        Assert.Equal("error during entity deserialization", Assert.Single(summary.Errors));
    }

    [Fact]
    public void ValidateEntity_RejectsParentsOnEnumEntity()
    {
        SchemaValidator validator = CreateValidator(SchemaTestData.LoadFixture("entity_enum_invalid.cedarschema"));
        Entity entity = CreateEntity("Plan", "parent", parents: [Uid("Document", "doc1")]);

        ValidationResult result = validator.ValidateEntity(entity);

        Assert.False(result.IsValid);
        Assert.Equal("invalid parent type \"Document\" for entity type \"Plan\"", Assert.Single(result.Errors));

        ValidationResult summary = validator.ValidateEntities(new EntityMap([entity]));

        Assert.False(summary.IsValid);
        Assert.Equal("entity does not conform to the schema", Assert.Single(summary.Errors));
    }

    [Fact]
    public void ValidateEntity_RejectsTagsOnEnumEntity()
    {
        SchemaValidator validator = CreateValidator(SchemaTestData.LoadFixture("entity_enum_invalid.cedarschema"));
        Entity entity = CreateEntity("Plan", "tag", tags: Record(("level", new CedarLong(1))));

        ValidationResult result = validator.ValidateEntity(entity);

        Assert.False(result.IsValid);
        Assert.Equal("[deser] entity type \"Plan\" does not allow tags", Assert.Single(result.Errors));

        ValidationResult summary = validator.ValidateEntities(new EntityMap([entity]));

        Assert.False(summary.IsValid);
        Assert.Equal("error during entity deserialization", Assert.Single(summary.Errors));
    }

    [Fact]
    public void ValidateEntity_RejectsUndeclaredEnumId()
    {
        SchemaValidator validator = CreateValidator(SchemaTestData.LoadFixture("entity_enum_invalid.cedarschema"));
        Entity entity = CreateEntity("Status", "bogus");

        ValidationResult result = validator.ValidateEntity(entity);

        Assert.False(result.IsValid);
        Assert.Equal(
            "entity `Status::\"bogus\"` is of an enumerated entity type, but `\"bogus\"` is not declared as a valid eid",
            Assert.Single(result.Errors));

        ValidationResult summary = validator.ValidateEntities(new EntityMap([entity]));

        Assert.False(summary.IsValid);
        Assert.Equal("entity does not conform to the schema", Assert.Single(summary.Errors));
    }

    [Fact]
    public void ValidateEntity_UndeclaredEnumIdReportedBeforeAttributes()
    {
        SchemaValidator validator = CreateValidator(SchemaTestData.LoadFixture("entity_enum_invalid.cedarschema"));
        Entity entity = CreateEntity("Status", "bogus", attributes: Record(("level", new CedarLong(1))));

        ValidationResult result = validator.ValidateEntity(entity);

        Assert.False(result.IsValid);
        Assert.Equal(
            "entity `Status::\"bogus\"` is of an enumerated entity type, but `\"bogus\"` is not declared as a valid eid",
            Assert.Single(result.Errors));

        ValidationResult summary = validator.ValidateEntities(new EntityMap([entity]));

        Assert.False(summary.IsValid);
        Assert.Equal("entity does not conform to the schema", Assert.Single(summary.Errors));
    }

    [Fact]
    public void ValidateEntity_RejectsUnknownEntityType()
    {
        SchemaValidator validator = CreateValidator("entity User;");

        Entity entity = CreateEntity("Ghost", "g1");

        ValidationResult result = validator.ValidateEntity(entity);

        Assert.False(result.IsValid);
        Assert.Equal("entity type \"Ghost\" not found in schema", result.Errors[0]);
    }

    [Fact]
    public void ValidateEntity_RejectsActionNotFoundInSchema()
    {
        SchemaValidator validator = CreateValidator("action view;");

        Entity entity = CreateEntity("Action", "missing");

        ValidationResult result = validator.ValidateEntity(entity);

        Assert.False(result.IsValid);
        Assert.Contains("not found in schema", result.Errors[0]);
    }

    [Fact]
    public void ValidateEntities_ReturnsDeserializationErrorMessage()
    {
        SchemaValidator validator = CreateValidator(
            """
            entity User {
                name: String,
            };
            """);

        EntityMap entities = new(
        [
            CreateEntity(
                "User",
                "alice",
                attributes: Record(
                    ("name", new CedarString("Alice")),
                    ("extra", new CedarLong(1))))
        ]);

        ValidationResult result = validator.ValidateEntities(entities);

        Assert.False(result.IsValid);
        Assert.Equal("error during entity deserialization", result.Errors[0]);
    }

    [Fact]
    public void ValidateEntities_ReturnsSchemaConformanceErrorMessage()
    {
        SchemaValidator validator = CreateValidator(
            """
            entity User {
                name: String,
            };
            """);

        EntityMap entities = new(
        [
            CreateEntity(
                "User",
                "alice",
                attributes: Record(("name", new CedarLong(1))))
        ]);

        ValidationResult result = validator.ValidateEntities(entities);

        Assert.False(result.IsValid);
        Assert.Equal("entity does not conform to the schema", result.Errors[0]);
    }

    [Fact]
    public void ValidateEntity_AcceptsDeclaredEnumParentAndAttribute()
    {
        SchemaValidator validator = CreateValidator(SchemaTestData.LoadFixture("entity_enum_invalid.cedarschema"));
        Entity entity = CreateEntity("User", "alice",
            parents: [Uid("Status", "inactive")],
            attributes: Record(("status", Uid("Status", "active"))));

        Assert.True(validator.ValidateEntity(entity).IsValid);
    }

    [Fact]
    public void ValidateEntity_RejectsUndeclaredEnumAttributeValue()
    {
        SchemaValidator validator = CreateValidator(SchemaTestData.LoadFixture("entity_enum_invalid.cedarschema"));
        Entity entity = CreateEntity("User", "bob", attributes: Record(("status", Uid("Status", "bogus"))));

        ValidationResult result = validator.ValidateEntity(entity);

        Assert.False(result.IsValid);
        Assert.Equal("attribute \"status\": " + EnumMsg("bogus"), Assert.Single(result.Errors));

        ValidationResult summary = validator.ValidateEntities(new EntityMap([entity]));

        Assert.False(summary.IsValid);
        Assert.Equal("entity does not conform to the schema", Assert.Single(summary.Errors));
    }

    [Fact]
    public void ValidateEntity_RejectsUndeclaredEnumParent()
    {
        SchemaValidator validator = CreateValidator(SchemaTestData.LoadFixture("entity_enum_invalid.cedarschema"));
        Entity entity = CreateEntity("User", "carol",
            parents: [Uid("Status", "bogus")],
            attributes: Record(("status", Uid("Status", "active"))));

        ValidationResult result = validator.ValidateEntity(entity);

        Assert.False(result.IsValid);
        Assert.Equal(EnumMsg("bogus"), Assert.Single(result.Errors));

        ValidationResult summary = validator.ValidateEntities(new EntityMap([entity]));

        Assert.False(summary.IsValid);
        Assert.Equal("entity does not conform to the schema", Assert.Single(summary.Errors));
    }

    [Fact]
    public void ValidateEntity_AcceptsDeclaredEnumTagValue()
    {
        SchemaValidator validator = CreateValidator(SchemaTestData.LoadFixture("entity_enum_invalid.cedarschema"));
        Entity entity = CreateEntity("Tagged", "t1", tags: Record(("level", Uid("Status", "active"))));

        Assert.True(validator.ValidateEntity(entity).IsValid);
    }

    [Fact]
    public void ValidateEntity_RejectsUndeclaredEnumTagValue()
    {
        SchemaValidator validator = CreateValidator(SchemaTestData.LoadFixture("entity_enum_invalid.cedarschema"));
        Entity entity = CreateEntity("Tagged", "t2", tags: Record(("level", Uid("Status", "bogus"))));

        ValidationResult result = validator.ValidateEntity(entity);

        Assert.False(result.IsValid);
        Assert.Equal(EnumMsg("bogus"), Assert.Single(result.Errors));

        ValidationResult summary = validator.ValidateEntities(new EntityMap([entity]));

        Assert.False(summary.IsValid);
        Assert.Equal("entity does not conform to the schema", Assert.Single(summary.Errors));
    }

    [Fact]
    public void ValidateEntity_RejectsUndeclaredEnumInSetAttribute()
    {
        SchemaValidator validator = CreateValidator(
            """
            entity Status enum ["active"];
            entity User { statuses: Set<Status> };
            """);
        Entity entity = CreateEntity("User", "u", attributes: Record(("statuses", new CedarSet(Uid("Status", "bogus")))));

        ValidationResult result = validator.ValidateEntity(entity);

        Assert.False(result.IsValid);
        Assert.Equal("attribute \"statuses\": set element: " + EnumMsg("bogus"), Assert.Single(result.Errors));
    }

    [Theory]
    [InlineData(ValidationMode.Strict)]
    [InlineData(ValidationMode.Permissive)]
    public void ValidateEntities_AcceptsDeclaredActionValues(ValidationMode mode)
    {
        SchemaValidator validator = new(
            SchemaDocument.UnmarshalCedar(SchemaTestData.LoadFixture("action_value_undeclared.cedarschema")).Resolve(), mode);
        Entity[] entities =
        [
            CreateEntity("Staff", "valid",
                attributes: Record(("primary", Uid("Action", "read")), ("grants", new CedarSet(Uid("Action", "read")))),
                tags: Record(("allowed", Uid("Action", "read")))),
            CreateEntity("Doc", "d1"),
            CreateEntity("NS::Member", "valid", attributes: Record(("op", Uid("NS::Action", "view"))))
        ];

        foreach (Entity entity in entities)
        {
            Assert.True(validator.ValidateEntity(entity).IsValid);
            Assert.True(validator.ValidateEntities(new EntityMap([entity])).IsValid);
        }

        Assert.True(validator.ValidateEntities(new EntityMap(entities)).IsValid);
    }

    [Theory]
    [InlineData(ValidationMode.Strict, "attribute", "attribute \"primary\": ")]
    [InlineData(ValidationMode.Permissive, "attribute", "attribute \"primary\": ")]
    [InlineData(ValidationMode.Strict, "set", "attribute \"grants\": set element: ")]
    [InlineData(ValidationMode.Permissive, "set", "attribute \"grants\": set element: ")]
    [InlineData(ValidationMode.Strict, "tag", "")]
    [InlineData(ValidationMode.Permissive, "tag", "")]
    [InlineData(ValidationMode.Strict, "namespace", "attribute \"op\": ")]
    [InlineData(ValidationMode.Permissive, "namespace", "attribute \"op\": ")]
    public void ValidateEntity_RejectsUndeclaredActionValues(ValidationMode mode, string scenario, string prefix)
    {
        SchemaValidator validator = new(
            SchemaDocument.UnmarshalCedar(SchemaTestData.LoadFixture("action_value_undeclared.cedarschema")).Resolve(), mode);
        EntityUid read = Uid("Action", "read");
        EntityUid undeclared = scenario == "namespace" ? Uid("NS::Action", "drop") : Uid("Action", "delete");
        Entity entity = scenario == "namespace"
            ? CreateEntity("NS::Member", "attribute", attributes: Record(("op", undeclared)))
            : CreateEntity("Staff", scenario,
                attributes: Record(
                    ("primary", scenario == "attribute" ? undeclared : read),
                    ("grants", new CedarSet(scenario == "set" ? undeclared : read))),
                tags: Record(("allowed", scenario == "tag" ? undeclared : read)));

        ValidationResult result = validator.ValidateEntity(entity);

        Assert.False(result.IsValid);
        Assert.Equal(
            prefix + $"found action entity `{undeclared}`, but it was not declared as an action in the schema",
            Assert.Single(result.Errors));

        ValidationResult summary = validator.ValidateEntities(new EntityMap([entity]));

        Assert.False(summary.IsValid);
        Assert.Equal("entity does not conform to the schema", Assert.Single(summary.Errors));
    }

    private static string EnumMsg(string id) =>
        $"entity `Status::\"{id}\"` is of an enumerated entity type, but `\"{id}\"` is not declared as a valid eid";

    private static SchemaValidator CreateValidator(string schemaText)
    {
        return new SchemaValidator(SchemaDocument.UnmarshalCedar(schemaText).Resolve());
    }

    private static Entity CreateEntity(
        string type,
        string id,
        IEnumerable<EntityUid>? parents = null,
        CedarRecord? attributes = null,
        CedarRecord? tags = null)
    {
        return new Entity(
            Uid(type, id),
            new EntityUidSet(parents ?? new List<EntityUid>()),
            attributes ?? new CedarRecord(),
            tags ?? new CedarRecord());
    }

    private static EntityUid Uid(string type, string id)
    {
        return new EntityUid(new EntityType(type), new CedarString(id));
    }

    private static CedarRecord Record(params (string Key, ICedarData Value)[] entries)
    {
        Dictionary<CedarString, ICedarData> values = [];
        foreach ((string key, ICedarData value) in entries)
        {
            values[new CedarString(key)] = value;
        }

        return new CedarRecord(values);
    }
}
