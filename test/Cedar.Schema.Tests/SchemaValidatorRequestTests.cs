using System.Collections.Generic;
using Cedar.Core;
using Cedar.Types;
using Xunit;

namespace Cedar.Schema.Tests;

public sealed class SchemaValidatorRequestTests
{
    [Fact]
    public void ValidateRequest_AcceptsMatchingRequest()
    {
        SchemaValidator validator = CreateValidator(
            """
            entity User;
            entity Photo;

            action view appliesTo {
                principal: User,
                resource: Photo,
                context: {
                    ok: Bool,
                }
            };
            """);

        Request request = new(
            new EntityUid(new EntityType("User"), new CedarString("alice")),
            new EntityUid(new EntityType("Action"), new CedarString("view")),
            new EntityUid(new EntityType("Photo"), new CedarString("p1")),
            new CedarRecord(new Dictionary<CedarString, ICedarData> { [new CedarString("ok")] = CedarBool.True }));

        ValidationResult result = validator.ValidateRequest(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void ValidateRequest_SkipsApplicabilityChecksWhenActionHasNoAppliesTo()
    {
        SchemaValidator validator = CreateValidator("action view;");

        Request request = new(
            new EntityUid(new EntityType("UnknownPrincipal"), new CedarString("alice")),
            new EntityUid(new EntityType("Action"), new CedarString("view")),
            new EntityUid(new EntityType("UnknownResource"), new CedarString("p1")),
            null);

        ValidationResult result = validator.ValidateRequest(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void ValidateRequest_RejectsUnknownAction()
    {
        SchemaValidator validator = CreateValidator("action view;");

        Request request = new(
            new EntityUid(new EntityType("User"), new CedarString("alice")),
            new EntityUid(new EntityType("Action"), new CedarString("missing")),
            new EntityUid(new EntityType("Photo"), new CedarString("p1")),
            null);

        ValidationResult result = validator.ValidateRequest(request);

        Assert.False(result.IsValid);
        Assert.Contains("does not exist", result.Errors[0]);
    }

    [Fact]
    public void ValidateRequest_RejectsUnknownPrincipalType()
    {
        SchemaValidator validator = CreateValidator(
            """
            entity User;
            entity Photo;

            action view appliesTo {
                principal: User,
                resource: Photo,
                context: {}
            };
            """);

        Request request = CreateRequest("UnknownPrincipal", "view", "Photo", "p1");

        ValidationResult result = validator.ValidateRequest(request);

        Assert.False(result.IsValid);
        Assert.Equal("principal type `UnknownPrincipal` is not declared in the schema", result.Errors[0]);
    }

    [Fact]
    public void ValidateRequest_RejectsInvalidPrincipalTypeForAction()
    {
        SchemaValidator validator = CreateValidator(
            """
            entity User;
            entity Admin;
            entity Photo;

            action view appliesTo {
                principal: User,
                resource: Photo,
                context: {}
            };
            """);

        Request request = CreateRequest("Admin", "view", "Photo", "p1");

        ValidationResult result = validator.ValidateRequest(request);

        Assert.False(result.IsValid);
        Assert.Equal("principal type `Admin` is not valid for `Action::\"view\"`", result.Errors[0]);
    }

    [Fact]
    public void ValidateRequest_RejectsUnknownResourceType()
    {
        SchemaValidator validator = CreateValidator(
            """
            entity User;
            entity Photo;

            action view appliesTo {
                principal: User,
                resource: Photo,
                context: {}
            };
            """);

        Request request = CreateRequest("User", "view", "UnknownResource", "p1");

        ValidationResult result = validator.ValidateRequest(request);

        Assert.False(result.IsValid);
        Assert.Equal("resource type `UnknownResource` is not declared in the schema", result.Errors[0]);
    }

    [Fact]
    public void ValidateRequest_RejectsInvalidResourceTypeForAction()
    {
        SchemaValidator validator = CreateValidator(
            """
            entity User;
            entity Photo;
            entity Document;

            action view appliesTo {
                principal: User,
                resource: Photo,
                context: {}
            };
            """);

        Request request = CreateRequest("User", "view", "Document", "d1");

        ValidationResult result = validator.ValidateRequest(request);

        Assert.False(result.IsValid);
        Assert.Equal("resource type `Document` is not valid for `Action::\"view\"`", result.Errors[0]);
    }

    [Fact]
    public void ValidateRequest_RejectsContextWithUnexpectedAttribute()
    {
        SchemaValidator validator = CreateValidator(
            """
            entity User;
            entity Photo;

            action view appliesTo {
                principal: User,
                resource: Photo,
                context: {
                    ok: Bool,
                }
            };
            """);

        Request request = CreateRequest(
            "User",
            "view",
            "Photo",
            "p1",
            Record(("ok", CedarBool.True), ("extra", new CedarLong(1))));

        ValidationResult result = validator.ValidateRequest(request);

        Assert.False(result.IsValid);
        Assert.Contains("context `", result.Errors[0]);
        Assert.Contains("is not valid for `Action::\"view\"`", result.Errors[0]);
    }

    [Fact]
    public void ValidateRequest_RejectsContextWithWrongAttributeType()
    {
        SchemaValidator validator = CreateValidator(
            """
            entity User;
            entity Photo;

            action view appliesTo {
                principal: User,
                resource: Photo,
                context: {
                    ok: Bool,
                }
            };
            """);

        Request request = CreateRequest(
            "User",
            "view",
            "Photo",
            "p1",
            Record(("ok", new CedarLong(1))));

        ValidationResult result = validator.ValidateRequest(request);

        Assert.False(result.IsValid);
        Assert.Contains("context `", result.Errors[0]);
        Assert.Contains("is not valid for `Action::\"view\"`", result.Errors[0]);
    }

    [Fact]
    public void ValidateRequest_AcceptsNullContextWhenSchemaHasEmptyContext()
    {
        SchemaValidator validator = CreateValidator(
            """
            entity User;
            entity Photo;

            action view appliesTo {
                principal: User,
                resource: Photo,
                context: {}
            };
            """);

        Request request = CreateRequest("User", "view", "Photo", "p1");

        ValidationResult result = validator.ValidateRequest(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void ValidateRequest_RejectsContextWithMissingRequiredAttribute()
    {
        SchemaValidator validator = CreateValidator(
            """
            entity User;
            entity Photo;

            action view appliesTo {
                principal: User,
                resource: Photo,
                context: {
                    ok: Bool,
                }
            };
            """);

        Request request = CreateRequest("User", "view", "Photo", "p1", new CedarRecord());

        ValidationResult result = validator.ValidateRequest(request);

        Assert.False(result.IsValid);
        Assert.Contains("context `{}` is not valid for `Action::\"view\"`", result.Errors[0]);
    }

    [Fact]
    public void ValidateRequest_AcceptsDeclaredEnumPrincipal()
    {
        SchemaValidator validator = CreateValidator(SchemaTestData.LoadFixture("entity_enum_invalid.cedarschema"));
        Request request = CreateRequest("Status", "check", "Document", "doc1", principalId: "active");

        Assert.True(validator.ValidateRequest(request).IsValid);
    }

    [Fact]
    public void ValidateRequest_RejectsUndeclaredEnumPrincipal()
    {
        SchemaValidator validator = CreateValidator(SchemaTestData.LoadFixture("entity_enum_invalid.cedarschema"));
        Request request = CreateRequest("Status", "check", "Document", "doc1", principalId: "bogus");

        ValidationResult result = validator.ValidateRequest(request);

        Assert.False(result.IsValid);
        Assert.Equal(EnumMsg("bogus"), Assert.Single(result.Errors));
    }

    [Fact]
    public void ValidateRequest_RejectsUndeclaredEnumInContext()
    {
        SchemaValidator validator = CreateValidator(SchemaTestData.LoadFixture("entity_enum_invalid.cedarschema"));
        Request request = CreateRequest("User", "view", "Document", "doc1",
            Record(("required", new EntityUid(new EntityType("Status"), new CedarString("bogus")))));

        ValidationResult result = validator.ValidateRequest(request);

        Assert.False(result.IsValid);
        Assert.Equal(EnumMsg("bogus"), Assert.Single(result.Errors));
    }

    [Fact]
    public void ValidateRequest_AcceptsDeclaredEnumResource()
    {
        SchemaValidator validator = CreateValidator(SchemaTestData.LoadFixture("entity_enum_invalid.cedarschema"));
        Request request = CreateRequest("User", "inspect", "Status", "active");

        Assert.True(validator.ValidateRequest(request).IsValid);
    }

    [Fact]
    public void ValidateRequest_RejectsUndeclaredEnumResource()
    {
        SchemaValidator validator = CreateValidator(SchemaTestData.LoadFixture("entity_enum_invalid.cedarschema"));
        Request request = CreateRequest("User", "inspect", "Status", "bogus");

        ValidationResult result = validator.ValidateRequest(request);

        Assert.False(result.IsValid);
        Assert.Equal(EnumMsg("bogus"), Assert.Single(result.Errors));
    }

    [Fact]
    public void ValidateRequest_AcceptsDeclaredEnumInContext()
    {
        SchemaValidator validator = CreateValidator(SchemaTestData.LoadFixture("entity_enum_invalid.cedarschema"));
        Request request = CreateRequest("User", "view", "Document", "doc1",
            Record(("required", new EntityUid(new EntityType("Status"), new CedarString("active")))));

        Assert.True(validator.ValidateRequest(request).IsValid);
    }

    [Theory]
    [InlineData("active", true)]
    [InlineData("bogus", false)]
    public void ValidateRequest_ValidatesEnumInNestedContext(string id, bool isValid)
    {
        SchemaValidator validator = CreateValidator(
            """
            entity Status enum ["active"];
            entity User;
            entity Document;
            action view appliesTo {
                principal: User,
                resource: Document,
                context: { nested: { statuses: Set<Status> } }
            };
            """);
        EntityUid status = new(new EntityType("Status"), new CedarString(id));
        Request request = CreateRequest("User", "view", "Document", "doc1",
            Record(("nested", Record(("statuses", new CedarSet(status))))));

        ValidationResult result = validator.ValidateRequest(request);

        Assert.Equal(isValid, result.IsValid);
        if (isValid)
        {
            Assert.Empty(result.Errors);
        }
        else
        {
            Assert.Equal(EnumMsg(id), Assert.Single(result.Errors));
        }
    }

    [Theory]
    [InlineData(ValidationMode.Strict, "read", true)]
    [InlineData(ValidationMode.Permissive, "read", true)]
    [InlineData(ValidationMode.Strict, "delete", false)]
    [InlineData(ValidationMode.Permissive, "delete", false)]
    public void ValidateRequest_ValidatesActionInContext(ValidationMode mode, string id, bool isValid)
    {
        SchemaValidator validator = new(
            SchemaDocument.UnmarshalCedar(SchemaTestData.LoadFixture("action_value_undeclared.cedarschema")).Resolve(), mode);
        EntityUid via = new(new EntityType("Action"), new CedarString(id));
        Request request = CreateRequest("Staff", "read", "Doc", "d1", Record(("via", via)), principalId: "valid");

        ValidationResult result = validator.ValidateRequest(request);

        Assert.Equal(isValid, result.IsValid);
        if (isValid)
        {
            Assert.Empty(result.Errors);
        }
        else
        {
            Assert.Equal("request's action `Action::\"delete\"` is not declared in the schema", Assert.Single(result.Errors));
        }
    }

    [Theory]
    [InlineData("read", true)]
    [InlineData("delete", false)]
    public void ValidateRequest_ValidatesActionInNestedContext(string id, bool isValid)
    {
        SchemaValidator validator = CreateValidator(
            """
            entity Staff;
            entity Doc;
            action read appliesTo {
                principal: Staff,
                resource: Doc,
                context: { nested: { via: Set<Action> } }
            };
            """);
        EntityUid via = new(new EntityType("Action"), new CedarString(id));
        Request request = CreateRequest("Staff", "read", "Doc", "d1",
            Record(("nested", Record(("via", new CedarSet(via))))));

        ValidationResult result = validator.ValidateRequest(request);

        Assert.Equal(isValid, result.IsValid);
        if (isValid)
        {
            Assert.Empty(result.Errors);
        }
        else
        {
            Assert.Equal("request's action `Action::\"delete\"` is not declared in the schema", Assert.Single(result.Errors));
        }
    }

    [Fact]
    public void ValidateRequest_ReportsFirstContextEnumErrorBeforeLaterActionError()
    {
        ResolvedSchema schema = SchemaDocument.UnmarshalCedar(
            """
            entity Status enum ["active"];
            entity Staff;
            entity Doc;
            action read appliesTo {
                principal: Staff,
                resource: Doc,
                context: { status: Status, via: Action }
            };
            """).Resolve();
        EntityUid read = new(new EntityType("Action"), new CedarString("read"));
        ResolvedAction action = schema.Actions[read];
        ResolvedAppliesTo appliesTo = action.AppliesTo!;
        // Frozen schema dictionaries do not guarantee declaration order.
        ResolvedRecordType context = appliesTo.Context with
        {
            Attributes = new Dictionary<string, ResolvedAttribute>
            {
                ["status"] = appliesTo.Context.Attributes["status"],
                ["via"] = appliesTo.Context.Attributes["via"]
            }
        };
        SchemaValidator validator = new(schema with
        {
            Actions = new Dictionary<EntityUid, ResolvedAction>
            {
                [read] = action with { AppliesTo = appliesTo with { Context = context } }
            }
        });
        Request request = CreateRequest("Staff", "read", "Doc", "d1",
            Record(
                ("status", new EntityUid(new EntityType("Status"), new CedarString("bogus"))),
                ("via", new EntityUid(new EntityType("Action"), new CedarString("delete")))));

        ValidationResult result = validator.ValidateRequest(request);

        Assert.False(result.IsValid);
        Assert.Equal(EnumMsg("bogus"), Assert.Single(result.Errors));
    }

    private static string EnumMsg(string id) =>
        $"entity `Status::\"{id}\"` is of an enumerated entity type, but `\"{id}\"` is not declared as a valid eid";

    private static SchemaValidator CreateValidator(string schemaText)
    {
        return new SchemaValidator(SchemaDocument.UnmarshalCedar(schemaText).Resolve());
    }

    private static Request CreateRequest(
        string principalType,
        string actionId,
        string resourceType,
        string resourceId,
        CedarRecord? context = null,
        string principalId = "alice")
    {
        return new Request(
            new EntityUid(new EntityType(principalType), new CedarString(principalId)),
            new EntityUid(new EntityType("Action"), new CedarString(actionId)),
            new EntityUid(new EntityType(resourceType), new CedarString(resourceId)),
            context);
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
