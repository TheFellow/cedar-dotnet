using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using Cedar.Ast;
using Cedar.Ast.Internal;
using Cedar.Core;
using Cedar.Types;
using Xunit;
using static Cedar.Ast.Values;

namespace Cedar.Tests.Json;

public sealed class PolicyJsonTests
{
    [Fact]
    public void UnmarshalJson_NullPolicyThrows()
    {
        Assert.Throws<JsonException>(() => Policy.UnmarshalJson("null"));
    }

    [Fact]
    public void MarshalJson_OmitsNullOptionalScopeFieldsAndAnnotations_WritesEmptyConditions()
    {
        Policy policy = new(CedarAst.Permit().Ast);

        string json = policy.MarshalJson();

        Assert.Contains("\"conditions\":[]", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"annotations\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"entity\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"entities\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"entity_type\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"in\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void MarshalJson_IncludesConditionAndAnnotationWhenPresent()
    {
        Policy policy = new(CedarAst.Annotation("env", "prod")
            .Permit()
            .When(Boolean(true))
            .Ast);

        string json = policy.MarshalJson();

        Assert.Contains("\"conditions\":[{\"kind\":\"when\"", json, StringComparison.Ordinal);
        Assert.Contains("\"annotations\":{\"env\":\"prod\"}", json, StringComparison.Ordinal);
    }

    [Fact]
    public void MarshalJson_PolicyWithoutConditions_WritesEmptyConditionsArray()
    {
        Assert.Equal(
            "{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[]}",
            new Policy(CedarAst.Permit().Ast).MarshalJson());
        Assert.Equal(
            "{\"effect\":\"forbid\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[]}",
            new Policy(CedarAst.Forbid().Ast).MarshalJson());
    }

    [Fact]
    public void MarshalJson_ActionInSetOneEntity_WritesEntity()
    {
        EntityUid uid = new(new EntityType("T"), new CedarString("42"));

        Assert.Equal(
            "{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"in\",\"entity\":{\"type\":\"T\",\"id\":\"42\"}},\"resource\":{\"op\":\"All\"},\"conditions\":[]}",
            new Policy(CedarAst.Permit().ActionInSet(uid).Ast).MarshalJson());
    }

    [Fact]
    public void MarshalJson_ActionInSetEmpty_WritesEmptyEntities()
    {
        Assert.Equal(
            "{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"in\",\"entities\":[]},\"resource\":{\"op\":\"All\"},\"conditions\":[]}",
            new Policy(CedarAst.Permit().ActionInSet().Ast).MarshalJson());
    }

    [Fact]
    public void MarshalJson_ScopeIsIn_WritesEntityWrapper()
    {
        EntityUid parent = new(new EntityType("P"), new CedarString("42"));
        Policy policy = new(CedarAst.Permit().ResourceIsIn("T", parent).Ast);

        string json = policy.MarshalJson();

        Assert.Contains("\"in\":{\"entity\":{\"type\":\"P\",\"id\":\"42\"}}", json, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_MissingConditions_DecodesAsNoConditions()
    {
        const string json = "{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"}}";

        Policy policy = Policy.UnmarshalJson(json);

        Assert.Empty(policy.Ast.Conditions);
        Assert.Equal(Effect.Permit, policy.Effect);
        Assert.Contains("\"conditions\":[]", policy.MarshalJson(), StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_AnnotationsDecodeInKeyOrder()
    {
        const string json = "{\"annotations\":{\"zeta\":\"1\",\"alpha\":\"2\",\"mid\":\"3\",\"beta\":\"4\",\"omega\":\"5\"},\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[]}";

        Policy policy = Policy.UnmarshalJson(json);

        Assert.Collection(
            policy.Ast.Annotations,
            annotation => Assert.Equal(new Annotation(new AnnotationKey("alpha"), new CedarString("2")), annotation),
            annotation => Assert.Equal(new Annotation(new AnnotationKey("beta"), new CedarString("4")), annotation),
            annotation => Assert.Equal(new Annotation(new AnnotationKey("mid"), new CedarString("3")), annotation),
            annotation => Assert.Equal(new Annotation(new AnnotationKey("omega"), new CedarString("5")), annotation),
            annotation => Assert.Equal(new Annotation(new AnnotationKey("zeta"), new CedarString("1")), annotation));
    }

    [Fact]
    public void UnmarshalJson_AnnotationsUseOrdinalKeyOrder()
    {
        const string json = "{\"annotations\":{\"alpha\":\"a\",\"Zeta\":\"z\",\"_x\":\"u\"},\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[]}";
        CultureInfo originalCulture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("en-US");

            Policy policy = Policy.UnmarshalJson(json);

            Assert.Collection(
                policy.Ast.Annotations,
                annotation => Assert.Equal("Zeta", annotation.Key.Value),
                annotation => Assert.Equal("_x", annotation.Key.Value),
                annotation => Assert.Equal("alpha", annotation.Key.Value));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Theory]
    [InlineData("{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[]}")]
    [InlineData("{\"effect\":\"forbid\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[]}")]
    [InlineData("{\"effect\":\"permit\",\"principal\":{\"op\":\"==\",\"entity\":{\"type\":\"T\",\"id\":\"42\"}},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[]}")]
    [InlineData("{\"effect\":\"permit\",\"principal\":{\"op\":\"is\",\"entity_type\":\"T\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[]}")]
    [InlineData("{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"in\",\"entities\":[]},\"resource\":{\"op\":\"All\"},\"conditions\":[]}")]
    [InlineData("{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"is\",\"entity_type\":\"T\",\"in\":{\"entity\":{\"type\":\"P\",\"id\":\"42\"}}},\"conditions\":[]}")]
    [InlineData("{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[],\"annotations\":{\"key\":\"value\"}}")]
    [InlineData("{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[{\"kind\":\"when\",\"body\":{\"Value\":{\"__extn\":{\"fn\":\"decimal\",\"arg\":\"42.24\"}}}}]}")]
    [InlineData("{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[{\"kind\":\"when\",\"body\":{\"Value\":{\"__extn\":{\"fn\":\"ip\",\"arg\":\"10.0.0.42/8\"}}}}]}")]
    [InlineData("{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[{\"kind\":\"when\",\"body\":{\"Value\":{\"__extn\":{\"fn\":\"datetime\",\"arg\":\"1970-01-01T00:00:01.000Z\"}}}}]}")]
    [InlineData("{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[{\"kind\":\"when\",\"body\":{\"Value\":{\"__extn\":{\"fn\":\"duration\",\"arg\":\"1s\"}}}}]}")]
    [InlineData("{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[{\"kind\":\"when\",\"body\":{\"Value\":{\"ips\":[{\"__extn\":{\"fn\":\"ip\",\"arg\":\"10.0.0.42/8\"}}]}}}]}")]
    [InlineData("{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[{\"kind\":\"when\",\"body\":{\"isInRange\":[{\"Value\":{\"__extn\":{\"fn\":\"ip\",\"arg\":\"10.0.0.43\"}}},{\"Value\":{\"__extn\":{\"fn\":\"ip\",\"arg\":\"10.0.0.42/8\"}}}]}}]}")]
    public void UnmarshalJson_CanonicalPolicyJson_RoundTripsExactly(string json)
    {
        Assert.Equal(json, Policy.UnmarshalJson(json).MarshalJson());
    }

    [Fact]
    public void UnmarshalJson_DecimalExtensionValue_IsCedarDecimal()
    {
        NodeValue node = UnmarshalConditionValueNode("""{"__extn":{"fn":"decimal","arg":"42.24"}}""");

        Assert.Equal(CedarDecimal.Parse("42.24"), Assert.IsType<CedarDecimal>(node.Value));
    }

    [Fact]
    public void UnmarshalJson_IpExtensionValue_IsCedarIpAddress()
    {
        NodeValue node = UnmarshalConditionValueNode("""{"__extn":{"fn":"ip","arg":"10.0.0.42/8"}}""");

        Assert.Equal(CedarIpAddress.Parse("10.0.0.42/8"), Assert.IsType<CedarIpAddress>(node.Value));
    }

    [Fact]
    public void UnmarshalJson_DatetimeExtensionValue_IsCedarDatetime()
    {
        NodeValue node = UnmarshalConditionValueNode("""{"__extn":{"fn":"datetime","arg":"1970-01-01T00:00:01.000Z"}}""");

        Assert.Equal(CedarDatetime.Parse("1970-01-01T00:00:01.000Z"), Assert.IsType<CedarDatetime>(node.Value));
    }

    [Fact]
    public void UnmarshalJson_DurationExtensionValue_IsCedarDuration()
    {
        NodeValue node = UnmarshalConditionValueNode("""{"__extn":{"fn":"duration","arg":"1s"}}""");

        Assert.Equal(CedarDuration.Parse("1s"), Assert.IsType<CedarDuration>(node.Value));
    }

    [Fact]
    public void MarshalJson_AstExtensionValues_WriteExtnValueForm()
    {
        string decimalJson = new Policy(CedarAst.Permit().When(Values.Decimal("42.24")).Ast).MarshalJson();
        string ipJson = new Policy(CedarAst.Permit().When(Values.IpAddr("10.0.0.42/8")).Ast).MarshalJson();

        Assert.Contains("\"body\":{\"Value\":{\"__extn\":{\"fn\":\"decimal\",\"arg\":\"42.24\"}}}", decimalJson, StringComparison.Ordinal);
        Assert.DoesNotContain("\"decimal\":[", decimalJson, StringComparison.Ordinal);
        Assert.Contains("\"body\":{\"Value\":{\"__extn\":{\"fn\":\"ip\",\"arg\":\"10.0.0.42/8\"}}}", ipJson, StringComparison.Ordinal);
        Assert.DoesNotContain("\"ip\":[", ipJson, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_ExtensionValueInSetAndRecord_PreservesValueType()
    {
        NodeValue node = UnmarshalConditionValueNode("""{"ips":[{"__extn":{"fn":"ip","arg":"10.0.0.42/8"}}]}""");

        CedarRecord record = Assert.IsType<CedarRecord>(node.Value);
        CedarSet ips = Assert.IsType<CedarSet>(record[new CedarString("ips")]);
        Assert.Equal(1, ips.Count);
        Assert.True(ips.Contains(CedarIpAddress.Parse("10.0.0.42/8")));
    }

    [Fact]
    public void UnmarshalJson_IsInRangeWithExtensionValues_PreservesValueArguments()
    {
        Policy policy = UnmarshalPolicyWithConditionBody("""
            {
              "isInRange": [
                { "Value": { "__extn": { "fn": "ip", "arg": "10.0.0.43" } } },
                { "Value": { "__extn": { "fn": "ip", "arg": "10.0.0.42/8" } } }
              ]
            }
            """);

        NodeExtensionCall call = Assert.IsType<NodeExtensionCall>(Assert.Single(policy.Ast.Conditions));
        Assert.Equal("isInRange", call.Name.Value);
        Assert.Equal(2, call.Args.Length);
        Assert.Equal(CedarIpAddress.Parse("10.0.0.43"), Assert.IsType<CedarIpAddress>(Assert.IsType<NodeValue>(call.Args[0]).Value));
        Assert.Equal(CedarIpAddress.Parse("10.0.0.42/8"), Assert.IsType<CedarIpAddress>(Assert.IsType<NodeValue>(call.Args[1]).Value));
    }

    [Fact]
    public void MarshalJson_ValueRecordWithReservedKey_Throws()
    {
        CedarRecord record = new(new RecordMap
        {
            [new CedarString("__entity")] = new CedarRecord(new RecordMap
            {
                [new CedarString("type")] = new CedarString("User"),
                [new CedarString("id")] = new CedarString("bob")
            })
        });
        Policy policy = new(CedarAst.Permit()
            .When(Variables.Context().Access("s").Equal(Value(record)))
            .Ast);

        Assert.ThrowsAny<JsonException>(() => policy.MarshalJson());
    }

    [Fact]
    public void UnmarshalJson_ScopeEqWithoutEntityThrowsJsonException()
    {
        const string json = """
            {
              "effect": "permit",
              "principal": { "op": "==" },
              "action": { "op": "All" },
              "resource": { "op": "All" }
            }
            """;

        JsonException exception = Assert.Throws<JsonException>(() => Policy.UnmarshalJson(json));

        Assert.Contains("Scope with op '==' must include 'entity'.", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_ScopeEntityWithDuplicateKeyThrowsJsonException()
    {
        const string json = """
            {
              "effect": "permit",
              "principal": {
                "op": "==",
                "entity": { "type": "User", "type": "User", "id": "a" }
              },
              "action": { "op": "All" },
              "resource": { "op": "All" }
            }
            """;

        Assert.Throws<JsonException>(() => Policy.UnmarshalJson(json));
    }

    [Fact]
    public void UnmarshalJson_PrincipalScopeInWithoutEntityThrowsJsonException()
    {
        const string json = """
            {
              "effect": "permit",
              "principal": { "op": "in" },
              "action": { "op": "All" },
              "resource": { "op": "All" }
            }
            """;

        JsonException exception = Assert.Throws<JsonException>(() => Policy.UnmarshalJson(json));

        Assert.Contains("Scope with op 'in' must include 'entity'.", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_PrincipalScopeInWithEntitiesListThrowsJsonException()
    {
        const string json = """
            {
              "effect": "permit",
              "principal": {
                "op": "in",
                "entities": [
                  { "type": "Group", "id": "admins" }
                ]
              },
              "action": { "op": "All" },
              "resource": { "op": "All" }
            }
            """;

        JsonException exception = Assert.Throws<JsonException>(() => Policy.UnmarshalJson(json));

        Assert.Contains("Scope with op 'in' must include 'entity'.", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_ActionScopeEqWithoutEntityThrowsJsonException()
    {
        const string json = """
            {
              "effect": "permit",
              "principal": { "op": "All" },
              "action": { "op": "==" },
              "resource": { "op": "All" }
            }
            """;

        JsonException exception = Assert.Throws<JsonException>(() => Policy.UnmarshalJson(json));

        Assert.Contains("Scope with op '==' must include 'entity'.", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_ActionScopeInWithEntitiesListSucceeds()
    {
        const string json = """
            {
              "effect": "permit",
              "principal": { "op": "All" },
              "action": {
                "op": "in",
                "entities": [
                  { "type": "Action", "id": "view" }
                ]
              },
              "resource": { "op": "All" }
            }
            """;

        Policy policy = Policy.UnmarshalJson(json);

        Assert.NotNull(policy);
    }

    [Fact]
    public void UnmarshalJson_ActionScopeInWithOneEntityList_DeserializesInSet()
    {
        const string json = "{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"in\",\"entities\":[{\"type\":\"T\",\"id\":\"42\"}]},\"resource\":{\"op\":\"All\"}}";

        Policy policy = Policy.UnmarshalJson(json);
        ScopeInSet set = Assert.IsType<ScopeInSet>(policy.Ast.ActionScope);
        string remarshaled = policy.MarshalJson();

        Assert.Equal(
            new EntityUid(new EntityType("T"), new CedarString("42")),
            Assert.Single(set.Entities));
        Assert.Contains(
            "\"action\":{\"op\":\"in\",\"entity\":{\"type\":\"T\",\"id\":\"42\"}}",
            remarshaled,
            StringComparison.Ordinal);
        Assert.DoesNotContain("\"entities\"", remarshaled, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_ActionScopeInWithEntitiesList_DeserializesInSet()
    {
        const string json = """
            {
              "effect": "permit",
              "principal": { "op": "All" },
              "action": {
                "op": "in",
                "entities": [
                  { "type": "Action", "id": "read" },
                  { "type": "Action", "id": "write" }
                ]
              },
              "resource": { "op": "All" }
            }
            """;

        Policy policy = Policy.UnmarshalJson(json);
        string remarshaled = policy.MarshalJson();

        Assert.Contains("\"entities\"", remarshaled, StringComparison.Ordinal);
        Assert.Contains("\"read\"", remarshaled, StringComparison.Ordinal);
        Assert.Contains("\"write\"", remarshaled, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_PrincipalScopeIs_DeserializesIsScope()
    {
        const string json = """
            {
              "effect": "permit",
              "principal": { "op": "is", "entity_type": "Admin" },
              "action": { "op": "All" },
              "resource": { "op": "All" }
            }
            """;

        Policy policy = Policy.UnmarshalJson(json);

        Assert.Contains("principal is Admin", policy.MarshalCedar(), StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_ScopeIsWithNullIn_DeserializesIsScope()
    {
        const string json = "{\"effect\":\"permit\",\"principal\":{\"op\":\"is\",\"entity_type\":\"T\",\"in\":null},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"}}";

        Policy policy = Policy.UnmarshalJson(json);

        Assert.IsType<ScopeIs>(policy.Ast.PrincipalScope);
    }

    [Fact]
    public void UnmarshalJson_PrincipalScopeIsIn_DeserializesIsInScope()
    {
        const string json = """
            {
              "effect": "permit",
              "principal": {
                "op": "is",
                "entity_type": "Admin",
                "in": { "entity": { "type": "Group", "id": "admins" } }
              },
              "action": { "op": "All" },
              "resource": { "op": "All" }
            }
            """;

        Policy policy = Policy.UnmarshalJson(json);

        Assert.Contains("principal is Admin in Group::\"admins\"", policy.MarshalCedar(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"effect":"permit","principal":{"op":"is"},"action":{"op":"All"},"resource":{"op":"All"}}""")]
    [InlineData("""{"effect":"permit","principal":{"op":"All"},"action":{"op":"All"},"resource":{"op":"is","entity_type":""}}""")]
    [InlineData("""{"effect":"permit","principal":{"op":"is","entity_type":null},"action":{"op":"All"},"resource":{"op":"All"}}""")]
    public void UnmarshalJson_ScopeIsWithoutNonEmptyEntityType_ThrowsJsonException(string json)
    {
        JsonException exception = Assert.Throws<JsonException>(() => Policy.UnmarshalJson(json));

        Assert.Contains("must include 'entity_type'", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("nullAnnotations", "{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"annotations\":null}", "$.annotations", "must not be null")]
    [InlineData("nullConditions", "{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":null}", "$.conditions", "must not be null")]
    [InlineData("actionScopeInNullEntities", "{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"in\",\"entities\":null},\"resource\":{\"op\":\"All\"}}", "$.action.entities", "must not be null")]
    [InlineData("principalScopeIsInMissingEntity", "{\"effect\":\"permit\",\"principal\":{\"op\":\"is\",\"entity_type\":\"T\",\"in\":{}},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"}}", null, "missing or null 'entity'")]
    [InlineData("principalScopeIsInNullEntity", "{\"effect\":\"permit\",\"principal\":{\"op\":\"is\",\"entity_type\":\"T\",\"in\":{\"entity\":null}},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"}}", null, "missing or null 'entity'")]
    [InlineData("unknownScopeIsInMember", "{\"effect\":\"permit\",\"principal\":{\"op\":\"is\",\"entity_type\":\"T\",\"in\":{\"entity\":{\"type\":\"P\",\"id\":\"42\"},\"x\":1}},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"}}", null, null)]
    [InlineData("hasMissingAttr", "{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[{\"kind\":\"when\",\"body\":{\"has\":{\"left\":{\"Var\":\"principal\"}}}}]}", null, null)]
    [InlineData("accessNullAttr", "{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[{\"kind\":\"when\",\"body\":{\".\":{\"left\":{\"Var\":\"principal\"},\"attr\":null}}}]}", null, null)]
    [InlineData("likeMissingPattern", "{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[{\"kind\":\"when\",\"body\":{\"like\":{\"left\":{\"Var\":\"principal\"}}}}]}", null, null)]
    [InlineData("likeNullPattern", "{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[{\"kind\":\"when\",\"body\":{\"like\":{\"left\":{\"Var\":\"principal\"},\"pattern\":null}}}]}", null, null)]
    [InlineData("actionScopeEntityAndNullEntities", "{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"in\",\"entity\":{\"type\":\"Action\",\"id\":\"a\"},\"entities\":null},\"resource\":{\"op\":\"All\"}}", "$.action.entities", "must not be null")]
    [InlineData("conditionMissingBody", "{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[{\"kind\":\"when\"}]}", null, "body")]
    public void UnmarshalJson_RejectsNullOrMissingPolicyMembers(
        string name,
        string json,
        string? expectedPath,
        string? expectedMessage)
    {
        JsonException exception = Assert.Throws<JsonException>(() => Policy.UnmarshalJson(json));

        Assert.False(string.IsNullOrEmpty(name));
        if (expectedPath is not null)
        {
            Assert.Equal(expectedPath, exception.Path);
        }

        if (expectedMessage is not null)
        {
            Assert.Contains(expectedMessage, exception.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void UnmarshalJson_ConditionMissingBody_DoesNotReportUnknownExtension()
    {
        const string json = "{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[{\"kind\":\"when\"}]}";

        JsonException exception = Assert.Throws<JsonException>(() => Policy.UnmarshalJson(json));

        Assert.DoesNotContain("is not a known extension function or method", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("unknownPolicyMember", "{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[],\"x\":1}")]
    // Unlike Rust Cedar, which ignores unknown members in most scopes.
    [InlineData("unknownScopeMember", "{\"effect\":\"permit\",\"principal\":{\"op\":\"All\",\"x\":1},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"}}")]
    [InlineData("unknownScopeIsInMember", "{\"effect\":\"permit\",\"principal\":{\"op\":\"is\",\"entity_type\":\"T\",\"in\":{\"entity\":{\"type\":\"P\",\"id\":\"42\"},\"x\":1}},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"}}")]
    [InlineData("unknownConditionMember", "{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"All\"},\"conditions\":[{\"kind\":\"when\",\"body\":{\"Value\":true},\"x\":1}]}")]
    [InlineData("unknownActionScopeMember", "{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"==\",\"entity\":{\"type\":\"Action\",\"id\":\"a\"},\"x\":1},\"resource\":{\"op\":\"All\"}}")]
    [InlineData("unknownResourceScopeMember", "{\"effect\":\"permit\",\"principal\":{\"op\":\"All\"},\"action\":{\"op\":\"All\"},\"resource\":{\"op\":\"is\",\"entity_type\":\"T\",\"x\":1}}")]
    public void UnmarshalJson_RejectsUnknownPolicyMembers(string name, string json)
    {
        Assert.False(string.IsNullOrEmpty(name));
        Assert.Throws<JsonException>(() => Policy.UnmarshalJson(json));
    }

    [Theory]
    [InlineData("expressionWithNoMembers", """{}""")]
    [InlineData("expressionWithTwoMembers", """{"Value":true,"Var":"principal"}""")]
    [InlineData("expressionWithNullAndAnotherMember", """{"Value":null,"Var":"principal"}""")]
    [InlineData("extensionTooMany", """{"ip":[{"Value":"10.0.0.42/8"}],"decimal":[{"Value":"3.14"}]}""")]
    [InlineData("extensionTooManyWithUnknown", """{"ip":[{"Value":"10.0.0.42/8"}],"pi":[{"Value":"3.14"}]}""")]
    [InlineData("nestedNoMembers", """{"!":{"arg":{}}}""")]
    [InlineData("nestedTwoMembers", """{"&&":{"left":{"Value":true,"Var":"principal"},"right":{"Value":true}}}""")]
    public void UnmarshalJson_ExpressionObjectMustHaveExactlyOneMember_ThrowsJsonException(string name, string body)
    {
        JsonException exception = Assert.Throws<JsonException>(() => UnmarshalPolicyWithConditionBody(body));

        Assert.False(string.IsNullOrEmpty(name));
        Assert.Contains("exactly one", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("nullValue", """{"Value":null}""")]
    [InlineData("nullVar", """{"Var":null}""")]
    [InlineData("nullBinaryOp", """{"==":null}""")]
    [InlineData("nullExtensionCall", """{"ip":null}""")]
    [InlineData("nullUnknownExtensionCall", """{"pi":null}""")]
    public void UnmarshalJson_ExpressionMemberNull_ThrowsJsonException(string name, string body)
    {
        JsonException exception = Assert.Throws<JsonException>(() => UnmarshalPolicyWithConditionBody(body));

        Assert.False(string.IsNullOrEmpty(name));
        Assert.Contains("cannot be null", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("is not a known extension function or method", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("andLeft", """{"&&":{"left":{"Var":"unknown"},"right":{"Value":24}}}""")]
    [InlineData("andRight", """{"&&":{"left":{"Value":24},"right":{"Var":"unknown"}}}""")]
    [InlineData("notArg", """{"!":{"arg":{"Var":"unknown"}}}""")]
    [InlineData("accessLeft", """{".":{"left":{"Var":"unknown"},"attr":"key"}}""")]
    [InlineData("likeLeft", """{"like":{"left":{"Var":"unknown"},"pattern":["Wildcard"]}}""")]
    [InlineData("isLeft", """{"is":{"left":{"Var":"unknown"},"entity_type":"T"}}""")]
    [InlineData("isIn", """{"is":{"left":{"Var":"resource"},"entity_type":"T","in":{"Var":"unknown"}}}""")]
    [InlineData("ifCond", """{"if-then-else":{"if":{"Var":"unknown"},"then":{"Value":42},"else":{"Value":24}}}""")]
    [InlineData("ifThen", """{"if-then-else":{"if":{"Value":true},"then":{"Var":"unknown"},"else":{"Value":24}}}""")]
    [InlineData("ifElse", """{"if-then-else":{"if":{"Value":true},"then":{"Value":42},"else":{"Var":"unknown"}}}""")]
    [InlineData("setElement", """{"Set":[{"Var":"unknown"},{"Value":"bananas"}]}""")]
    [InlineData("recordValue", """{"Record":{"key":{"Var":"unknown"}}}""")]
    [InlineData("extensionArg", """{"ip":[{"Var":"unknown"}]}""")]
    [InlineData("nullRecordValue", """{"Record":{"a":null}}""")]
    public void UnmarshalJson_InvalidOperand_ThrowsJsonException(string name, string body)
    {
        Assert.False(string.IsNullOrEmpty(name));
        Assert.Throws<JsonException>(() => UnmarshalPolicyWithConditionBody(body));
    }

    [Theory]
    [InlineData("trailingComma", """{"Value":true,}""")]
    [InlineData("invalidMemberName", """{1:2}""")]
    public void UnmarshalJson_MalformedExpressionJson_ThrowsJsonException(string name, string body)
    {
        Assert.False(string.IsNullOrEmpty(name));
        Assert.Throws<JsonException>(() => UnmarshalPolicyWithConditionBody(body));
    }

    [Theory]
    [InlineData("""{ "type": "Type", "id": "id" }""")]
    [InlineData("""{ "id": "id", "type": "Type" }""")]
    [InlineData("""{ "type": "Type", "id": "\u0069d" }""")]
    [InlineData("""{ "type": "Type", "\u0069d": "id" }""")]
    [InlineData("""{ "__entity": { "type": "Type", "id": "id" } }""")]
    [InlineData("""{ "type": "Other", "id": "other", "__entity": { "type": "Type", "id": "id" } }""")]
    [InlineData("""{ "type": "Type", "id": "id", "floob": "blah" }""")]
    [InlineData("""{ "__entity": { "type": "Type", "id": "id", "floob": "blah" } }""")]
    public void UnmarshalJson_PrincipalScopeEq_AcceptsImplicitAndExplicitEntityUidForms(string entityJson)
    {
        string json = $$"""
            {
              "effect": "permit",
              "principal": { "op": "==", "entity": {{entityJson}} },
              "action": { "op": "All" },
              "resource": { "op": "All" }
            }
            """;

        Policy policy = Policy.UnmarshalJson(json);

        ScopeEq scope = Assert.IsType<ScopeEq>(policy.Ast.PrincipalScope);
        Assert.Equal(new EntityUid(new EntityType("Type"), new CedarString("id")), scope.Entity);
    }

    [Fact]
    public void UnmarshalJson_ActionScopeInSet_AcceptsExplicitEntityUidForm()
    {
        const string json = """
            {
              "effect": "permit",
              "principal": { "op": "All" },
              "action": {
                "op": "in",
                "entities": [
                  { "__entity": { "type": "Action", "id": "read" } },
                  { "type": "Action", "id": "write" }
                ]
              },
              "resource": { "op": "All" }
            }
            """;

        Policy policy = Policy.UnmarshalJson(json);

        Assert.Contains("action in [Action::\"read\", Action::\"write\"]", policy.MarshalCedar(), StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_ResourceScopeIsIn_AcceptsExplicitEntityUidForm()
    {
        const string json = """
            {
              "effect": "permit",
              "principal": { "op": "All" },
              "action": { "op": "All" },
              "resource": {
                "op": "is",
                "entity_type": "Doc",
                "in": { "entity": { "__entity": { "type": "Folder", "id": "f" } } }
              }
            }
            """;

        Policy policy = Policy.UnmarshalJson(json);

        Assert.Contains("resource is Doc in Folder::\"f\"", policy.MarshalCedar(), StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_PrincipalScopeIn_AcceptsExplicitEntityUidForm()
    {
        const string json = """
            {
              "effect": "permit",
              "principal": {
                "op": "in",
                "entity": { "__entity": { "type": "Group", "id": "admins" } }
              },
              "action": { "op": "All" },
              "resource": { "op": "All" }
            }
            """;

        Policy policy = Policy.UnmarshalJson(json);

        ScopeIn scope = Assert.IsType<ScopeIn>(policy.Ast.PrincipalScope);
        Assert.Equal(new EntityUid(new EntityType("Group"), new CedarString("admins")), scope.Entity);
    }

    [Theory]
    [InlineData("\"floob\"")]
    [InlineData("{}")]
    [InlineData("""{ "__entity": "wrong type" }""")]
    [InlineData("""{ "type": 123, "id": "123" }""")]
    [InlineData("""{ "type": "Type", "id": 123 }""")]
    [InlineData("""{ "type": "Type" }""")]
    [InlineData("""{ "id": "id" }""")]
    [InlineData("""{ "type": "Type", "id": "id", "\u0069d": "duplicate" }""")]
    [InlineData("""{ "type": "Type", "id": "\uD800" }""")]
    [InlineData("""{ "type": "Type", "id": "id", "extra": { "x": 1, "x": 2 } }""")]
    public void UnmarshalJson_PrincipalScopeEq_InvalidEntityUidThrowsJsonException(string entityJson)
    {
        string json = $$"""
            {
              "effect": "permit",
              "principal": { "op": "==", "entity": {{entityJson}} },
              "action": { "op": "All" },
              "resource": { "op": "All" }
            }
            """;

        Assert.Throws<JsonException>(() => Policy.UnmarshalJson(json));
    }

    [Fact]
    public void MarshalJson_ScopeEntityUidStaysImplicitAndRoundTrips()
    {
        const string input = """
            {
              "effect": "permit",
              "principal": { "op": "==", "entity": { "type": "NS::Type", "id": "a\"b\\c" } },
              "action": { "op": "All" },
              "resource": { "op": "All" }
            }
            """;
        Policy policy = Policy.UnmarshalJson(input);

        string json = policy.MarshalJson();
        Policy roundTripped = Policy.UnmarshalJson(json);

        Assert.Contains("\"entity\":{\"type\":\"NS::Type\",\"id\":\"a\\\"b\\\\c\"}", json, StringComparison.Ordinal);
        Assert.DoesNotContain("__entity", json, StringComparison.Ordinal);
        Assert.Equal(json, roundTripped.MarshalJson());
        Assert.Equal(policy.Ast.PrincipalScope, roundTripped.Ast.PrincipalScope);
    }

    [Fact]
    public void UnmarshalJson_PrincipalScopeEqWithNullEntityThrowsJsonException()
    {
        const string json = """
            {
              "effect": "permit",
              "principal": { "op": "==", "entity": null },
              "action": { "op": "All" },
              "resource": { "op": "All" }
            }
            """;

        JsonException exception = Assert.Throws<JsonException>(() => Policy.UnmarshalJson(json));

        Assert.Contains("Scope with op '==' must include 'entity'.", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_UnknownTopLevelScopeKeyThrowsJsonException()
    {
        const string json = """
            {
              "effect": "permit",
              "principal": { "op": "All", "floob": 1 },
              "action": { "op": "All" },
              "resource": { "op": "All" }
            }
            """;

        Assert.Throws<JsonException>(() => Policy.UnmarshalJson(json));
    }

    [Fact]
    public void UnmarshalJson_UnknownExtensionFunction_ThrowsJsonException()
    {
        JsonException exception = Assert.Throws<JsonException>(
            () => UnmarshalPolicyWithConditionBody("""{"not_an_extension_function": []}"""));

        Assert.Contains("not_an_extension_function", exception.Message, StringComparison.Ordinal);
        Assert.Contains("is not a known extension function or method", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_ExtensionMethodNoArgs_ThrowsJsonException()
    {
        JsonException exception = Assert.Throws<JsonException>(
            () => UnmarshalPolicyWithConditionBody("""{"isInRange": []}"""));

        Assert.Contains("isInRange", exception.Message, StringComparison.Ordinal);
        Assert.Contains("requires a receiver argument", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("isIpv4")]
    [InlineData("lessThan")]
    [InlineData("toDays")]
    public void UnmarshalJson_OtherExtensionMethodsNoArgs_ThrowJsonException(string method)
    {
        JsonException exception = Assert.Throws<JsonException>(
            () => UnmarshalPolicyWithConditionBody($$"""{"{{method}}": []}"""));

        Assert.Contains($"method-style extension function `{method}` requires a receiver argument",
            exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_ConstructorExtensionNoArgs_NotRejectedForMissingReceiver()
    {
        Exception? exception = Xunit.Record.Exception(() => UnmarshalPolicyWithConditionBody("""{"ip": []}"""));

        Assert.True(exception is null
            || !exception.Message.Contains("requires a receiver argument", StringComparison.Ordinal));
    }

    [Fact]
    public void UnmarshalJson_ValueNode_BoolTrue_IsCedarBoolTrue()
    {
        NodeValue node = UnmarshalConditionValueNode("true");

        Assert.Equal(CedarBool.True, node.Value);
    }

    [Fact]
    public void UnmarshalJson_ValueNode_BoolFalse_IsCedarBoolFalse()
    {
        NodeValue node = UnmarshalConditionValueNode("false");

        Assert.Equal(CedarBool.False, node.Value);
    }

    [Fact]
    public void UnmarshalJson_ValueNode_Long_IsCedarLong()
    {
        NodeValue node = UnmarshalConditionValueNode("42");

        Assert.Equal(new CedarLong(42), node.Value);
    }

    [Fact]
    public void UnmarshalJson_ValueNode_ExplicitEntity_IsEntityUid()
    {
        NodeValue node = UnmarshalConditionValueNode("""
            { "__entity": { "type": "User", "id": "alice" } }
            """);

        EntityUid uid = Assert.IsType<EntityUid>(node.Value);
        Assert.Equal(new EntityType("User"), uid.Type);
        Assert.Equal(new CedarString("alice"), uid.Id);
    }

    [Fact]
    public void UnmarshalJson_ValueNode_NonIntegerNumber_ThrowsJsonException()
    {
        JsonException exception = Assert.Throws<JsonException>(() => UnmarshalConditionValueNode("3.14"));

        Assert.Contains("signed 64-bit integer", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_ConditionBodyDecimalExtensionCall_IsNodeExtensionCall()
    {
        const string bodyJson = """
            { "decimal": [{ "Value": "1.0" }] }
            """;

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);

        NodeExtensionCall call = Assert.IsType<NodeExtensionCall>(Assert.Single(policy.Ast.Conditions));
        Assert.Equal("decimal", call.Name.Value);

        NodeValue arg = Assert.IsType<NodeValue>(Assert.Single(call.Args));
        Assert.Equal(new CedarString("1.0"), Assert.IsType<CedarString>(arg.Value));

        string remarshaled = policy.MarshalJson();
        Assert.Contains("\"decimal\":[{\"Value\":\"1.0\"}]", remarshaled, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_ConditionBodyIpExtensionCall_IsNodeExtensionCall()
    {
        const string bodyJson = """
            { "ip": [{ "Value": "127.0.0.1" }] }
            """;

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);

        NodeExtensionCall call = Assert.IsType<NodeExtensionCall>(Assert.Single(policy.Ast.Conditions));
        Assert.Equal("ip", call.Name.Value);

        NodeValue arg = Assert.IsType<NodeValue>(Assert.Single(call.Args));
        Assert.Equal(new CedarString("127.0.0.1"), Assert.IsType<CedarString>(arg.Value));

        string remarshaled = policy.MarshalJson();
        Assert.Contains("\"ip\":[{\"Value\":\"127.0.0.1\"}]", remarshaled, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_ConditionBodyLessThanExtensionCall_RoundTripsNestedDecimalCalls()
    {
        const string bodyJson = """
            {
              "lessThan": [
                { "decimal": [{ "Value": "1.0" }] },
                { "decimal": [{ "Value": "2.0" }] }
              ]
            }
            """;

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);

        NodeExtensionCall call = Assert.IsType<NodeExtensionCall>(Assert.Single(policy.Ast.Conditions));
        Assert.Equal("lessThan", call.Name.Value);
        Assert.Equal(2, call.Args.Length);

        NodeExtensionCall left = Assert.IsType<NodeExtensionCall>(call.Args[0]);
        NodeExtensionCall right = Assert.IsType<NodeExtensionCall>(call.Args[1]);

        Assert.Equal("decimal", left.Name.Value);
        Assert.Equal("decimal", right.Name.Value);
        Assert.Equal(new CedarString("1.0"), Assert.IsType<CedarString>(Assert.IsType<NodeValue>(Assert.Single(left.Args)).Value));
        Assert.Equal(new CedarString("2.0"), Assert.IsType<CedarString>(Assert.IsType<NodeValue>(Assert.Single(right.Args)).Value));

        string remarshaled = policy.MarshalJson();
        Assert.Contains("\"lessThan\":[{\"decimal\":[{\"Value\":\"1.0\"}]},{\"decimal\":[{\"Value\":\"2.0\"}]}]", remarshaled, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_ConditionBodyIsIpv4ExtensionCall_RoundTripsNestedIpCall()
    {
        const string bodyJson = """
            {
              "isIpv4": [
                { "ip": [{ "Value": "127.0.0.1" }] }
              ]
            }
            """;

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);

        NodeExtensionCall call = Assert.IsType<NodeExtensionCall>(Assert.Single(policy.Ast.Conditions));
        Assert.Equal("isIpv4", call.Name.Value);

        NodeExtensionCall arg = Assert.IsType<NodeExtensionCall>(Assert.Single(call.Args));
        Assert.Equal("ip", arg.Name.Value);
        Assert.Equal(new CedarString("127.0.0.1"), Assert.IsType<CedarString>(Assert.IsType<NodeValue>(Assert.Single(arg.Args)).Value));

        string remarshaled = policy.MarshalJson();
        Assert.Contains("\"isIpv4\":[{\"ip\":[{\"Value\":\"127.0.0.1\"}]}]", remarshaled, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_ConditionBodyIsInRangeExtensionCall_RoundTripsNestedIpCalls()
    {
        const string bodyJson = """
            {
              "isInRange": [
                { "ip": [{ "Value": "192.168.1.10" }] },
                { "ip": [{ "Value": "192.168.1.0/24" }] }
              ]
            }
            """;

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);

        NodeExtensionCall call = Assert.IsType<NodeExtensionCall>(Assert.Single(policy.Ast.Conditions));
        Assert.Equal("isInRange", call.Name.Value);
        Assert.Equal(2, call.Args.Length);

        NodeExtensionCall left = Assert.IsType<NodeExtensionCall>(call.Args[0]);
        NodeExtensionCall right = Assert.IsType<NodeExtensionCall>(call.Args[1]);

        Assert.Equal("ip", left.Name.Value);
        Assert.Equal("ip", right.Name.Value);
        Assert.Equal(new CedarString("192.168.1.10"), Assert.IsType<CedarString>(Assert.IsType<NodeValue>(Assert.Single(left.Args)).Value));
        Assert.Equal(new CedarString("192.168.1.0/24"), Assert.IsType<CedarString>(Assert.IsType<NodeValue>(Assert.Single(right.Args)).Value));

        string remarshaled = policy.MarshalJson();
        Assert.Contains("\"isInRange\":[{\"ip\":[{\"Value\":\"192.168.1.10\"}]},{\"ip\":[{\"Value\":\"192.168.1.0/24\"}]}]", remarshaled, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_ConditionBodyIsSet_DeserializesSetNode()
    {
        const string bodyJson = """
            {
              "Set": [
                { "Value": true },
                { "Value": 42 }
              ]
            }
            """;

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);

        NodeSet set = Assert.IsType<NodeSet>(Assert.Single(policy.Ast.Conditions));
        Assert.Equal(2, set.Elements.Length);

        NodeValue first = Assert.IsType<NodeValue>(set.Elements[0]);
        Assert.Equal(CedarBool.True, first.Value);

        NodeValue second = Assert.IsType<NodeValue>(set.Elements[1]);
        Assert.Equal(new CedarLong(42), second.Value);
    }

    [Fact]
    public void UnmarshalJson_ConditionBodyIsRecord_DeserializesRecordNode()
    {
        const string bodyJson = """
            {
              "Record": {
                "x": { "Value": "hello" }
              }
            }
            """;

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);

        NodeRecord record = Assert.IsType<NodeRecord>(Assert.Single(policy.Ast.Conditions));
        NodeRecordElement element = Assert.Single(record.Elements);

        Assert.Equal(new CedarString("x"), element.Key);
        Assert.Equal(new CedarString("hello"), Assert.IsType<NodeValue>(element.Value).Value);
    }

    [Fact]
    public void RoundTrip_SetNodeCondition_PreservesStructure()
    {
        Policy policy = new(CedarAst.Permit()
            .When(Set(Long(1), Long(2)))
            .Ast);

        string json = policy.MarshalJson();
        Policy roundTripped = Policy.UnmarshalJson(json);

        NodeSet set = Assert.IsType<NodeSet>(Assert.Single(roundTripped.Ast.Conditions));
        Assert.Equal(2, set.Elements.Length);
        Assert.Equal(new CedarLong(1), Assert.IsType<NodeValue>(set.Elements[0]).Value);
        Assert.Equal(new CedarLong(2), Assert.IsType<NodeValue>(set.Elements[1]).Value);
    }

    [Fact]
    public void RoundTrip_RecordNodeCondition_PreservesStructure()
    {
        Policy policy = new(CedarAst.Permit()
            .When(RecordNodes(new Dictionary<string, Node>
            {
                ["name"] = Boolean(true)
            }))
            .Ast);

        string json = policy.MarshalJson();
        Policy roundTripped = Policy.UnmarshalJson(json);

        NodeRecord record = Assert.IsType<NodeRecord>(Assert.Single(roundTripped.Ast.Conditions));
        NodeRecordElement element = Assert.Single(record.Elements);

        Assert.Equal(new CedarString("name"), element.Key);
        Assert.Equal(CedarBool.True, Assert.IsType<NodeValue>(element.Value).Value);
    }

    [Fact]
    public void UnmarshalJson_ConditionBodyIfThenElse_DeserializesNodeIfThenElse()
    {
        const string bodyJson = """
            {
              "if-then-else": {
                "if": { "Value": true },
                "then": { "Value": 1 },
                "else": { "Value": 2 }
              }
            }
            """;

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);

        NodeIfThenElse node = Assert.IsType<NodeIfThenElse>(Assert.Single(policy.Ast.Conditions));
        Assert.Equal(CedarBool.True, Assert.IsType<NodeValue>(node.If).Value);
        Assert.Equal(new CedarLong(1), Assert.IsType<NodeValue>(node.Then).Value);
        Assert.Equal(new CedarLong(2), Assert.IsType<NodeValue>(node.Else).Value);
    }

    [Fact]
    public void RoundTrip_IfThenElseCondition_PreservesIfThenElseJsonShape()
    {
        const string bodyJson = """
            {
              "if-then-else": {
                "if": { "Value": true },
                "then": { "Value": 1 },
                "else": { "Value": 2 }
              }
            }
            """;

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);

        string json = policy.MarshalJson();
        Policy roundTripped = Policy.UnmarshalJson(json);

        Assert.Contains("\"if-then-else\"", json, StringComparison.Ordinal);
        Assert.Contains("\"if\":{\"Value\":true}", json, StringComparison.Ordinal);
        Assert.Contains("\"then\":{\"Value\":1}", json, StringComparison.Ordinal);
        Assert.Contains("\"else\":{\"Value\":2}", json, StringComparison.Ordinal);

        NodeIfThenElse node = Assert.IsType<NodeIfThenElse>(Assert.Single(roundTripped.Ast.Conditions));
        Assert.Equal(CedarBool.True, Assert.IsType<NodeValue>(node.If).Value);
        Assert.Equal(new CedarLong(1), Assert.IsType<NodeValue>(node.Then).Value);
        Assert.Equal(new CedarLong(2), Assert.IsType<NodeValue>(node.Else).Value);
    }

    [Fact]
    public void MarshalJson_LikeSingleWildcard_EmitsCorrectPatternArray()
    {
        Policy policy = new(CedarAst.Permit()
            .When(String("text").Like(new CedarPattern(Wildcard.Instance)))
            .Ast);

        string json = policy.MarshalJson();

        Assert.Contains("\"like\"", json, StringComparison.Ordinal);
        Assert.Contains("\"pattern\":[\"Wildcard\"]", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"pattern\":\"*\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void MarshalJson_LikeSingleLiteral_EmitsLiteralObject()
    {
        Policy policy = new(CedarAst.Permit()
            .When(String("text").Like(new CedarPattern("foo")))
            .Ast);

        string json = policy.MarshalJson();

        Assert.Contains("\"like\"", json, StringComparison.Ordinal);
        Assert.Contains("\"pattern\":[{\"Literal\":\"foo\"}]", json, StringComparison.Ordinal);
    }

    [Fact]
    public void MarshalJson_LikeWildcardThenLiteral_EmitsArrayWithBothComponents()
    {
        Policy policy = new(CedarAst.Permit()
            .When(String("text").Like(new CedarPattern(Wildcard.Instance, "foo")))
            .Ast);

        string json = policy.MarshalJson();

        Assert.Contains("\"pattern\":[\"Wildcard\",{\"Literal\":\"foo\"}]", json, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_LikeSingleWildcard_RoundTripsStructuredPattern()
    {
        Policy policy = UnmarshalPolicyWithConditionBody("""
            {
              "like": {
                "left": { "Value": "text" },
                "pattern": ["Wildcard"]
              }
            }
            """);

        NodeLike like = Assert.IsType<NodeLike>(Assert.Single(policy.Ast.Conditions));
        Assert.Equal(new CedarPattern(Wildcard.Instance), like.Pattern);

        string json = policy.MarshalJson();
        Assert.Contains("\"pattern\":[\"Wildcard\"]", json, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_LikeSingleLiteral_RoundTripsStructuredPattern()
    {
        Policy policy = UnmarshalPolicyWithConditionBody("""
            {
              "like": {
                "left": { "Value": "text" },
                "pattern": [{ "Literal": "foo" }]
              }
            }
            """);

        NodeLike like = Assert.IsType<NodeLike>(Assert.Single(policy.Ast.Conditions));
        Assert.Equal(new CedarPattern("foo"), like.Pattern);

        string json = policy.MarshalJson();
        Assert.Contains("\"pattern\":[{\"Literal\":\"foo\"}]", json, StringComparison.Ordinal);
    }

    [Fact]
    public void MarshalJson_LikeLiteralThenWildcard_EmitsCorrectPatternArray()
    {
        Policy policy = new(CedarAst.Permit()
            .When(String("text").Like(new CedarPattern("foo", Wildcard.Instance)))
            .Ast);

        string json = policy.MarshalJson();

        Assert.Contains("\"pattern\":[{\"Literal\":\"foo\"},\"Wildcard\"]", json, StringComparison.Ordinal);
    }

    [Fact]
    public void MarshalJson_LikeLiteralWithAsteriskThenWildcard_EmitsCorrectPatternArray()
    {
        Policy policy = new(CedarAst.Permit()
            .When(String("text").Like(new CedarPattern("f*oo", Wildcard.Instance)))
            .Ast);

        string json = policy.MarshalJson();

        Assert.Contains("\"pattern\":[{\"Literal\":\"f*oo\"},\"Wildcard\"]", json, StringComparison.Ordinal);
    }

    [Fact]
    public void MarshalJson_LikeLiteralSandwich_EmitsCorrectPatternArray()
    {
        Policy policy = new(CedarAst.Permit()
            .When(String("text").Like(new CedarPattern("foo", Wildcard.Instance, "bar")))
            .Ast);

        string json = policy.MarshalJson();

        Assert.Contains("\"pattern\":[{\"Literal\":\"foo\"},\"Wildcard\",{\"Literal\":\"bar\"}]", json, StringComparison.Ordinal);
    }

    [Fact]
    public void MarshalJson_LikeWildcardSandwich_EmitsCorrectPatternArray()
    {
        Policy policy = new(CedarAst.Permit()
            .When(String("text").Like(new CedarPattern(Wildcard.Instance, "foo", Wildcard.Instance)))
            .Ast);

        string json = policy.MarshalJson();

        Assert.Contains("\"pattern\":[\"Wildcard\",{\"Literal\":\"foo\"},\"Wildcard\"]", json, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_LikeDoubleWildcard_MergesToSingleWildcardComponent()
    {
        Policy policy = UnmarshalPolicyWithConditionBody("""
            {
              "like": {
                "left": { "Value": "text" },
                "pattern": ["Wildcard", "Wildcard", { "Literal": "foo" }]
              }
            }
            """);

        NodeLike like = Assert.IsType<NodeLike>(Assert.Single(policy.Ast.Conditions));
        Assert.Equal(new CedarPattern(Wildcard.Instance, "foo"), like.Pattern);

        string json = policy.MarshalJson();
        Assert.Contains("\"pattern\":[\"Wildcard\",{\"Literal\":\"foo\"}]", json, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_LikeDoubleLiteral_MergesAdjacentLiteralComponents()
    {
        Policy policy = UnmarshalPolicyWithConditionBody("""
            {
              "like": {
                "left": { "Value": "text" },
                "pattern": ["Wildcard", { "Literal": "foo" }, { "Literal": "bar" }]
              }
            }
            """);

        NodeLike like = Assert.IsType<NodeLike>(Assert.Single(policy.Ast.Conditions));
        Assert.Equal(new CedarPattern(Wildcard.Instance, "foobar"), like.Pattern);

        string json = policy.MarshalJson();
        Assert.Contains("\"pattern\":[\"Wildcard\",{\"Literal\":\"foobar\"}]", json, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_LikePatternMustBeArray_ThrowsJsonException()
    {
        Assert.Throws<JsonException>(() => UnmarshalPolicyWithConditionBody("""
            {
              "like": {
                "left": { "Value": "text" },
                "pattern": "Wildcard"
              }
            }
            """));
    }

    [Fact]
    public void UnmarshalJson_LikeEmptyPattern_DecodesAsEmptyPattern()
    {
        Policy policy = UnmarshalPolicyWithConditionBody("""
            {
              "like": {
                "left": { "Value": "text" },
                "pattern": []
              }
            }
            """);

        NodeLike like = Assert.IsType<NodeLike>(Assert.Single(policy.Ast.Conditions));
        Assert.Equal(new CedarPattern(), like.Pattern);
        Assert.True(like.Pattern.Match(new CedarString(string.Empty)));
        Assert.False(like.Pattern.Match(new CedarString("text")));
    }

    [Fact]
    public void UnmarshalJson_LikePatternWildcardIsCaseSensitive_ThrowsJsonException()
    {
        Assert.Throws<JsonException>(() => UnmarshalPolicyWithConditionBody("""
            {
              "like": {
                "left": { "Value": "text" },
                "pattern": ["wildcard"]
              }
            }
            """));
    }

    [Fact]
    public void UnmarshalJson_LikePatternRejectsUnexpectedStringComponent_ThrowsJsonException()
    {
        Assert.Throws<JsonException>(() => UnmarshalPolicyWithConditionBody("""
            {
              "like": {
                "left": { "Value": "text" },
                "pattern": ["cardwild"]
              }
            }
            """));
    }

    [Fact]
    public void UnmarshalJson_LikePatternLiteralKeyIsCaseSensitive_ThrowsJsonException()
    {
        Assert.Throws<JsonException>(() => UnmarshalPolicyWithConditionBody("""
            {
              "like": {
                "left": { "Value": "text" },
                "pattern": [{ "literal": "foo" }]
              }
            }
            """));
    }

    [Fact]
    public void UnmarshalJson_LikePatternLiteralObjectMustContainLiteralKey_ThrowsJsonException()
    {
        Assert.Throws<JsonException>(() => UnmarshalPolicyWithConditionBody("""
            {
              "like": {
                "left": { "Value": "text" },
                "pattern": [{ "figurative": "haha" }]
              }
            }
            """));
    }

    [Fact]
    public void UnmarshalJson_LikePatternLiteralObjectMustContainOnlyLiteralKey_ThrowsJsonException()
    {
        Assert.Throws<JsonException>(() => UnmarshalPolicyWithConditionBody("""
            {
              "like": {
                "left": { "Value": "text" },
                "pattern": [{ "Literal": "foo", "Figurative": "haha" }]
              }
            }
            """));
    }

    [Fact]
    public void UnmarshalJson_LikePatternLiteralValueMustBeString_ThrowsJsonException()
    {
        Assert.Throws<JsonException>(() => UnmarshalPolicyWithConditionBody("""
            {
              "like": {
                "left": { "Value": "text" },
                "pattern": [{ "Literal": 2 }]
              }
            }
            """));
    }

    [Fact]
    public void UnmarshalJson_RecordNullValue_ThrowsJsonException()
    {
        JsonException ex = Assert.Throws<JsonException>(() => UnmarshalPolicyWithConditionBody("""
            { "Record": { "a": null } }
            """));
        Assert.Contains("\"a\"", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_RecordPairsNullValue_ThrowsJsonException()
    {
        Assert.Throws<JsonException>(() => UnmarshalPolicyWithConditionBody("""
            { "Record": { "pairs": [ { "key": "a", "value": null } ] } }
            """));
    }

    [Fact]
    public void UnmarshalJson_UnknownScopeOp_ThrowsJsonException()
    {
        const string json = """
            {
              "effect": "permit",
              "principal": { "op": "???" },
              "action": { "op": "All" },
              "resource": { "op": "All" }
            }
            """;

        Assert.Throws<JsonException>(() => Policy.UnmarshalJson(json));
    }

    [Fact]
    public void UnmarshalJson_UnknownActionOp_ThrowsJsonException()
    {
        const string json = """
            {
              "effect": "permit",
              "principal": { "op": "All" },
              "action": { "op": "???" },
              "resource": { "op": "All" }
            }
            """;

        Assert.Throws<JsonException>(() => Policy.UnmarshalJson(json));
    }

    [Fact]
    public void UnmarshalJson_UnknownResourceOp_ThrowsJsonException()
    {
        const string json = """
            {
              "effect": "permit",
              "principal": { "op": "All" },
              "action": { "op": "All" },
              "resource": { "op": "???" }
            }
            """;

        Assert.Throws<JsonException>(() => Policy.UnmarshalJson(json));
    }

    [Fact]
    public void UnmarshalJson_UnknownVariable_ThrowsJsonException()
    {
        const string json = """
            {
              "effect": "permit",
              "principal": { "op": "All" },
              "action": { "op": "All" },
              "resource": { "op": "All" },
              "conditions": [{ "kind": "when", "body": { "Var": "unknown" } }]
            }
            """;

        Assert.Throws<JsonException>(() => Policy.UnmarshalJson(json));
    }

    [Fact]
    public void UnmarshalJson_NotOperator_DeserializesAsNodeNot()
    {
        const string bodyJson = """
            { "!": { "arg": { "Value": true } } }
            """;

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);

        NodeNot not = Assert.IsType<NodeNot>(Assert.Single(policy.Ast.Conditions));
        Assert.IsType<NodeValue>(not.Arg);
    }

    [Fact]
    public void UnmarshalJson_TopLevelNotOperator_MarshaledAsUnlessCondition()
    {
        const string bodyJson = """
            { "!": { "arg": { "Value": true } } }
            """;

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);
        string json = policy.MarshalJson();

        Assert.Contains("\"unless\"", json, StringComparison.Ordinal);

        Policy roundTripped = Policy.UnmarshalJson(json);
        Assert.IsType<NodeNot>(Assert.Single(roundTripped.Ast.Conditions));
    }

    [Fact]
    public void UnmarshalJson_NegateOperator_RoundTrips()
    {
        const string bodyJson = """
            { "neg": { "arg": { "Value": 42 } } }
            """;

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);

        NodeNegate negate = Assert.IsType<NodeNegate>(Assert.Single(policy.Ast.Conditions));
        Assert.IsType<NodeValue>(negate.Arg);

        string json = policy.MarshalJson();
        Assert.Contains("\"neg\"", json, StringComparison.Ordinal);

        Policy roundTripped = Policy.UnmarshalJson(json);
        Assert.IsType<NodeNegate>(Assert.Single(roundTripped.Ast.Conditions));
    }

    [Fact]
    public void UnmarshalJson_InOperator_RoundTrips()
    {
        const string bodyJson = """
            { "in": { "left": { "Value": 42 }, "right": { "Value": 24 } } }
            """;

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);

        NodeIn node = Assert.IsType<NodeIn>(Assert.Single(policy.Ast.Conditions));
        Assert.IsType<NodeValue>(node.Left);
        Assert.IsType<NodeValue>(node.Right);
    }

    [Fact]
    public void UnmarshalJson_HasOperator_RoundTrips()
    {
        const string bodyJson = """
            { "has": { "left": { "Var": "context" }, "attr": "key" } }
            """;

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);

        NodeHas has = Assert.IsType<NodeHas>(Assert.Single(policy.Ast.Conditions));
        Assert.IsType<NodeVariable>(has.Arg);
        Assert.Equal("key", has.Attribute.Value);
    }

    [Fact]
    public void UnmarshalJson_GetTagOperator_RoundTrips()
    {
        const string bodyJson = """
            { "getTag": { "left": { "Var": "principal" }, "right": { "Value": "key" } } }
            """;

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);

        NodeGetTag getTag = Assert.IsType<NodeGetTag>(Assert.Single(policy.Ast.Conditions));
        Assert.IsType<NodeVariable>(getTag.Left);
        Assert.IsType<NodeValue>(getTag.Right);
    }

    [Fact]
    public void UnmarshalJson_HasTagOperator_RoundTrips()
    {
        const string bodyJson = """
            { "hasTag": { "left": { "Var": "principal" }, "right": { "Value": "key" } } }
            """;

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);

        NodeHasTag hasTag = Assert.IsType<NodeHasTag>(Assert.Single(policy.Ast.Conditions));
        Assert.IsType<NodeVariable>(hasTag.Left);
        Assert.IsType<NodeValue>(hasTag.Right);
    }

    [Fact]
    public void UnmarshalJson_IsOperator_RoundTrips()
    {
        const string bodyJson = """
            { "is": { "left": { "Var": "resource" }, "entity_type": "T" } }
            """;

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);

        NodeIs node = Assert.IsType<NodeIs>(Assert.Single(policy.Ast.Conditions));
        Assert.IsType<NodeVariable>(node.Left);
        Assert.Equal("T", node.EntityType.Value);
    }

    [Fact]
    public void UnmarshalJson_IsExpressionWithNullIn_DeserializesAsNodeIs()
    {
        const string bodyJson = "{ \"is\": { \"left\": { \"Var\": \"principal\" }, \"entity_type\": \"T\", \"in\": null } }";

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);

        Assert.IsType<NodeIs>(Assert.Single(policy.Ast.Conditions));
    }

    [Theory]
    [InlineData("""{ "is": { "left": { "Var": "principal" } } }""")]
    [InlineData("""{ "is": { "left": { "Var": "principal" }, "entity_type": "" } }""")]
    public void UnmarshalJson_IsExpressionWithoutNonEmptyEntityType_ThrowsJsonException(string bodyJson)
    {
        Assert.Throws<JsonException>(() => UnmarshalPolicyWithConditionBody(bodyJson));
    }

    [Fact]
    public void UnmarshalJson_IsInOperator_RoundTrips()
    {
        const string bodyJson = """
            { "is": { "left": { "Var": "resource" }, "entity_type": "T", "in": { "Value": { "__entity": { "type": "P", "id": "42" } } } } }
            """;

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);

        NodeIsIn node = Assert.IsType<NodeIsIn>(Assert.Single(policy.Ast.Conditions));
        Assert.IsType<NodeVariable>(node.Left);
        Assert.Equal("T", node.EntityType.Value);
    }

    [Fact]
    public void UnmarshalJson_IsEmptyOperator_RoundTrips()
    {
        const string bodyJson = """
            { "isEmpty": { "arg": { "Value": 42 } } }
            """;

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);

        NodeIsEmpty node = Assert.IsType<NodeIsEmpty>(Assert.Single(policy.Ast.Conditions));
        Assert.IsType<NodeValue>(node.Arg);
    }

    [Fact]
    public void UnmarshalJson_ContainsOperator_RoundTrips()
    {
        const string bodyJson = """
            { "contains": { "left": { "Value": 42 }, "right": { "Value": 24 } } }
            """;

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);

        NodeContains node = Assert.IsType<NodeContains>(Assert.Single(policy.Ast.Conditions));
        Assert.IsType<NodeValue>(node.Left);
        Assert.IsType<NodeValue>(node.Right);
    }

    [Fact]
    public void UnmarshalJson_ContainsAllOperator_RoundTrips()
    {
        const string bodyJson = """
            { "containsAll": { "left": { "Value": 42 }, "right": { "Value": 24 } } }
            """;

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);

        NodeContainsAll node = Assert.IsType<NodeContainsAll>(Assert.Single(policy.Ast.Conditions));
        Assert.IsType<NodeValue>(node.Left);
        Assert.IsType<NodeValue>(node.Right);
    }

    [Fact]
    public void UnmarshalJson_ContainsAnyOperator_RoundTrips()
    {
        const string bodyJson = """
            { "containsAny": { "left": { "Value": 42 }, "right": { "Value": 24 } } }
            """;

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);

        NodeContainsAny node = Assert.IsType<NodeContainsAny>(Assert.Single(policy.Ast.Conditions));
        Assert.IsType<NodeValue>(node.Left);
        Assert.IsType<NodeValue>(node.Right);
    }

    [Fact]
    public void UnmarshalJson_AccessOperator_RoundTrips()
    {
        const string bodyJson = """
            { ".": { "left": { "Var": "context" }, "attr": "key" } }
            """;

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);

        NodeAccess node = Assert.IsType<NodeAccess>(Assert.Single(policy.Ast.Conditions));
        Assert.IsType<NodeVariable>(node.Arg);
    }

    [Fact]
    public void UnmarshalJson_VariableNodes_RoundTrip()
    {
        string[] variables = ["principal", "action", "resource", "context"];

        foreach (string varName in variables)
        {
            string bodyJson = $$"""{ "Var": "{{varName}}" }""";
            Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);
            NodeVariable node = Assert.IsType<NodeVariable>(Assert.Single(policy.Ast.Conditions));
            Assert.Equal(varName, node.Name.Value);
        }
    }

    [Fact]
    public void UnmarshalJson_AllBinaryOperators_RoundTrip()
    {
        (string Op, Type NodeType)[] operators =
        [
            ("==", typeof(NodeEquals)),
            ("!=", typeof(NodeNotEquals)),
            ("<", typeof(NodeLessThan)),
            ("<=", typeof(NodeLessThanOrEqual)),
            (">", typeof(NodeGreaterThan)),
            (">=", typeof(NodeGreaterThanOrEqual)),
            ("&&", typeof(NodeAnd)),
            ("||", typeof(NodeOr)),
            ("+", typeof(NodeAdd)),
            ("-", typeof(NodeSub)),
            ("*", typeof(NodeMult)),
        ];

        foreach ((string op, Type expectedType) in operators)
        {
            string bodyJson = $$"""{ "{{op}}": { "left": { "Value": 42 }, "right": { "Value": 24 } } }""";
            Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);
            INode node = Assert.Single(policy.Ast.Conditions);
            Assert.IsType(expectedType, node);
        }
    }

    [Fact]
    public void UnmarshalJson_EntityValue_RoundTrips()
    {
        const string bodyJson = """
            { "Value": { "__entity": { "type": "T", "id": "42" } } }
            """;

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);

        NodeValue node = Assert.IsType<NodeValue>(Assert.Single(policy.Ast.Conditions));
        EntityUid uid = Assert.IsType<EntityUid>(node.Value);
        Assert.Equal(new EntityType("T"), uid.Type);
        Assert.Equal(new CedarString("42"), uid.Id);
    }

    [Fact]
    public void UnmarshalJson_StringValue_RoundTrips()
    {
        const string bodyJson = """
            { "Value": "bananas" }
            """;

        Policy policy = UnmarshalPolicyWithConditionBody(bodyJson);

        NodeValue node = Assert.IsType<NodeValue>(Assert.Single(policy.Ast.Conditions));
        Assert.Equal(new CedarString("bananas"), node.Value);
    }

    private static NodeValue UnmarshalConditionValueNode(string valueJson)
    {
        Policy policy = UnmarshalPolicyWithConditionBody($$"""
            { "Value": {{valueJson}} }
            """);

        INode condition = Assert.Single(policy.Ast.Conditions);
        return Assert.IsType<NodeValue>(condition);
    }

    private static Policy UnmarshalPolicyWithConditionBody(string bodyJson)
    {
        string json = $$"""
            {
              "effect": "permit",
              "principal": { "op": "All" },
              "action": { "op": "All" },
              "resource": { "op": "All" },
              "conditions": [
                {
                  "kind": "when",
                  "body": {{bodyJson}}
                }
              ]
            }
            """;

        return Policy.UnmarshalJson(json);
    }
}
