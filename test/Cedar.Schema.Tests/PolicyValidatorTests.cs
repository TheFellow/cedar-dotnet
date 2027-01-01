using System;
using System.Collections.Generic;
using System.Linq;
using Cedar.Ast;
using Cedar.Core;
using Cedar.Types;
using Xunit;

namespace Cedar.Schema.Tests;

public sealed class PolicyValidatorTests
{
    public static IEnumerable<object[]> CapabilityExpressionCases()
    {
        foreach (ValidationMode mode in ValidationModes())
        {
            yield return [mode, "policy0", null!];
            yield return [mode, "policy1", null!];
            yield return [mode, "policy2", "for policy `policy2`, unable to guarantee safety of access to tag `context.other` on entity type `User`"];
            yield return [mode, "policy3", null!];
            yield return [mode, "policy4", null!];
            yield return [mode, "policy5", "for policy `policy5`, unable to guarantee safety of access to tag `context.key` on entity type `User`"];
            yield return [mode, "policy6", null!];
            yield return [mode, "policy7", "for policy `policy7`, unable to guarantee safety of access to optional attribute `foo`"];
        }
    }

    public static IEnumerable<object[]> UnsafeOptionalAccessPathCases()
    {
        foreach (ValidationMode mode in ValidationModes())
        {
            yield return [mode, "policy0", "for policy `policy0`, unable to guarantee safety of access to optional attribute `meta.s` on entity type `Document`"];
            yield return [mode, "policy1", "for policy `policy1`, unable to guarantee safety of access to optional attribute `meta.inner.s` on entity type `Document`"];
            yield return [mode, "policy2", "for policy `policy2`, unable to guarantee safety of access to optional attribute `meta.s` on entity type `User`"];
            yield return [mode, "policy3", "for policy `policy3`, unable to guarantee safety of access to optional attribute `session.s` in context for Action::\"view\""];
            yield return [mode, "policy4", "for policy `policy4`, unable to guarantee safety of access to optional attribute `s`"];
        }
    }

    public static IEnumerable<object[]> LubRecordOptionalityCases()
    {
        const string optionalityMismatch = "the types {opt?: Long,req: Long,} and {opt: Long,req: Long,} are not compatible";

        for (int index = 0; index < 10; index++)
        {
            yield return [ValidationMode.Permissive, $"policy{index}", null!];
        }

        yield return [ValidationMode.Strict, "policy0", optionalityMismatch];
        yield return [ValidationMode.Strict, "policy1", optionalityMismatch];
        yield return [ValidationMode.Strict, "policy2", optionalityMismatch];
        yield return [ValidationMode.Strict, "policy3", optionalityMismatch];
        yield return [ValidationMode.Strict, "policy4", optionalityMismatch];
        yield return [ValidationMode.Strict, "policy5", "the types {inner: {a?: Long,},} and {inner: {a: Long,},} are not compatible"];
        yield return [ValidationMode.Strict, "policy6", null!];
        yield return [ValidationMode.Strict, "policy7", "the types {opt?: Long,req: Long,} and {req: Long,} are not compatible"];
        yield return [ValidationMode.Strict, "policy8", optionalityMismatch];
        yield return [ValidationMode.Strict, "policy9", optionalityMismatch];
    }

    public static IEnumerable<object[]> ComparisonSameTypeCases()
    {
        foreach (ValidationMode mode in ValidationModes())
        {
            yield return [mode, "policy0", new[] { "for policy `policy0`, unexpected type: expected Long but saw datetime" }];
            yield return [mode, "policy1", new[] { "for policy `policy1`, unexpected type: expected Long but saw datetime" }];
            yield return [mode, "policy2", new[] { "for policy `policy2`, unexpected type: expected datetime but saw duration" }];
            yield return [mode, "policy3", new[] { "for policy `policy3`, unexpected type: expected Long but saw duration" }];
            yield return [mode, "policy4", new[] { "for policy `policy4`, unexpected type: expected Long but saw duration" }];
            yield return [mode, "policy5", new[] { "for policy `policy5`, unexpected type: expected duration but saw datetime" }];
            yield return [mode, "policy6", new[] { "for policy `policy6`, unexpected type: expected datetime but saw duration" }];
            yield return [mode, "policy7", new[] { "for policy `policy7`, unexpected type: expected Long but saw datetime" }];
            yield return [mode, "policy8", new[] { "for policy `policy8`, unexpected type: expected Long but saw duration" }];
            yield return [mode, "policy9", new[] { "for policy `policy9`, unexpected type: expected datetime but saw duration" }];
            yield return [mode, "policy10", Array.Empty<string>()];
            yield return [mode, "policy11", Array.Empty<string>()];
            yield return [mode, "policy12", Array.Empty<string>()];
            yield return [mode, "policy13", new[] { "for policy `policy13`, unexpected type: expected datetime but saw String" }];
            yield return [mode, "policy14", new[] { "for policy `policy14`, unexpected type: expected Long but saw String" }];
            yield return [mode, "policy15", new[] { "for policy `policy15`, unexpected type: expected datetime but saw String" }];
            yield return [mode, "policy16", new[] { "for policy `policy16`, unexpected type: expected duration but saw String" }];
            yield return [mode, "policy17", new[] { "for policy `policy17`, unexpected type: expected Long but saw decimal" }];
            yield return [mode, "policy18", new[] { "for policy `policy18`, unexpected type: expected duration but saw decimal" }];
            yield return
            [
                mode,
                "policy19",
                new[]
                {
                    "for policy `policy19`, unexpected type: expected datetime, or duration, or Long but saw String",
                    "for policy `policy19`, unexpected type: expected datetime, or duration, or Long but saw String"
                }
            ];
            yield return
            [
                mode,
                "policy20",
                new[]
                {
                    "for policy `policy20`, unexpected type: expected datetime, or duration, or Long but saw __cedar::internal::True",
                    "for policy `policy20`, unexpected type: expected datetime, or duration, or Long but saw decimal"
                }
            ];
            yield return
            [
                mode,
                "policy21",
                new[]
                {
                    "for policy `policy21`, unexpected type: expected Long but saw String",
                    "for policy `policy21`, unexpected type: expected Long but saw datetime"
                }
            ];
            yield return [mode, "policy22", new[] { "for policy `policy22`, attribute `missing` in context for Action::\"view\" not found" }];
            yield return
            [
                mode,
                "policy23",
                new[]
                {
                    "for policy `policy23`, unexpected type: expected Long but saw Bool",
                    "for policy `policy23`, unexpected type: expected Long but saw String"
                }
            ];
        }
    }

    public static IEnumerable<object[]> EntityEnumInvalidCases()
    {
        static string Bogus(string id) =>
            $"for policy `{id}`: entity `Status::\"bogus\"` is of an enumerated entity type, but `\"bogus\"` is not declared as a valid eid";

        foreach (ValidationMode mode in ValidationModes())
        {
            yield return [mode, "policy0", Array.Empty<string>()];
            yield return [mode, "policy1", new[] { Bogus("policy1") }];
            yield return [mode, "policy2", new[] { Bogus("policy2") }];
            yield return [mode, "policy3", new[] { Bogus("policy3") }];
            yield return [mode, "policy4", new[] { "for policy `policy4`: entity `Status::\"o\\'k\"` is of an enumerated entity type, but `\"o\\'k\"` is not declared as a valid eid" }];
            yield return
            [
                mode,
                "policy5",
                new[]
                {
                    "for policy `policy5`, unable to find an applicable action given the policy scope constraints",
                    Bogus("policy5")
                }
            ];
            yield return [mode, "policy6", new[] { Bogus("policy6"), Bogus("policy6") }];
            yield return
            [
                mode,
                "policy7",
                new[]
                {
                    "for policy `policy7`, attribute `missing` on entity type `Status` not found",
                    Bogus("policy7")
                }
            ];
            yield return [mode, "policy8", new[] { Bogus("policy8") }];
        }
    }

    [Theory]
    [MemberData(nameof(CapabilityExpressionCases))]
    public void ValidatePolicy_TracksCapabilitiesOnArbitraryExpressions(ValidationMode mode, string policyId, string? expectedError)
    {
        AssertFixturePolicy("capability_expressions", mode, policyId, expectedError);
    }

    [Theory]
    [MemberData(nameof(UnsafeOptionalAccessPathCases))]
    public void ValidatePolicy_ReportsFullUnsafeOptionalAccessPaths(ValidationMode mode, string policyId, string expectedError)
    {
        AssertFixturePolicy("unsafe_optional_access_paths", mode, policyId, expectedError);
    }

    [Theory]
    [MemberData(nameof(LubRecordOptionalityCases))]
    public void ValidatePolicy_RejectsRecordOptionalityMismatchInStrictMode(ValidationMode mode, string policyId, string? expectedError)
    {
        AssertFixturePolicy("lub_record_optionality", mode, policyId, expectedError);
    }

    [Theory]
    [MemberData(nameof(ComparisonSameTypeCases))]
    public void ValidatePolicy_RequiresMatchingComparisonOperandTypes(ValidationMode mode, string policyId, string[] expectedErrors)
    {
        AssertFixturePolicyErrors("comparison_same_type", mode, policyId, expectedErrors);
    }

    [Theory]
    [MemberData(nameof(EntityEnumInvalidCases))]
    public void ValidatePolicy_ReportsUndeclaredEnumEntityIds(ValidationMode mode, string policyId, string[] expectedErrors)
    {
        AssertFixturePolicyErrors("entity_enum_invalid", mode, policyId, expectedErrors);
    }

    [Theory]
    [InlineData(ValidationMode.Strict)]
    [InlineData(ValidationMode.Permissive)]
    public void ValidatePolicy_AcceptsActionTypedValueComparison(ValidationMode mode)
    {
        AssertFixturePolicyErrors("action_value_undeclared", mode, "policy0", []);
    }

    [Fact]
    public void ValidatePolicy_ReportsUnprefixedEnumErrorForEmptyPolicyId()
    {
        SchemaValidator validator = CreateValidator(
            """
            entity Status enum ["active", "inactive"];
            entity Document;
            action check appliesTo { principal: Status, resource: Document };
            """);
        Policy policy = Policy.UnmarshalCedar(
            """
            permit(principal == Status::"bogus", action == Action::"check", resource);
            """);

        ValidationResult result = validator.ValidatePolicy("", policy);

        Assert.False(result.IsValid);
        Assert.Equal(
            "entity `Status::\"bogus\"` is of an enumerated entity type, but `\"bogus\"` is not declared as a valid eid",
            Assert.Single(result.Errors));
    }

    [Theory]
    [InlineData(ValidationMode.Strict)]
    [InlineData(ValidationMode.Permissive)]
    public void ValidatePolicy_ChecksEnumIdsInNestedExpressionsInSourceOrder(ValidationMode mode)
    {
        SchemaValidator validator = new(
            SchemaDocument.UnmarshalCedar(SchemaTestData.LoadFixture("entity_enum_invalid.cedarschema")).Resolve(),
            mode);
        Policy policy = Policy.UnmarshalCedar(
            """
            permit(
                principal is User in Status::"principal",
                action == Action::"inspect",
                resource == Status::"resource"
            ) when {
                [Status::"set"].contains(
                    if true then { value: Status::"then" }.value else Status::"else"
                )
            } unless { resource == Status::"unless" };
            """);

        ValidationResult result = validator.ValidatePolicy("nested", policy);

        Assert.False(result.IsValid);
        string[] ids = ["principal", "resource", "set", "then", "else", "unless"];
        Assert.Equal(
            ids.Select(static id => $"for policy `nested`: entity `Status::\"{id}\"` is of an enumerated entity type, but `\"{id}\"` is not declared as a valid eid").ToArray(),
            result.Errors.ToArray());
    }

    [Theory]
    [InlineData(ValidationMode.Strict)]
    [InlineData(ValidationMode.Permissive)]
    public void ValidatePolicy_ReportsEnumErrorsBetweenScopeAndActionApplicationErrors(ValidationMode mode)
    {
        SchemaValidator validator = new(
            SchemaDocument.UnmarshalCedar(SchemaTestData.LoadFixture("entity_enum_invalid.cedarschema")).Resolve(),
            mode);
        Policy policy = Policy.UnmarshalCedar(
            """
            permit(principal == Status::"bogus", action == Action::"view", resource == Unknown::"doc");
            """);

        ValidationResult result = validator.ValidatePolicy("ordered", policy);

        Assert.False(result.IsValid);
        Assert.Collection(
            result.Errors,
            static error => Assert.Equal("for policy `ordered`, unrecognized entity type `Unknown`", error),
            static error => Assert.Equal("for policy `ordered`: entity `Status::\"bogus\"` is of an enumerated entity type, but `\"bogus\"` is not declared as a valid eid", error),
            static error => Assert.Equal("for policy `ordered`, unable to find an applicable action given the policy scope constraints", error));
    }

    [Fact]
    public void ValidatePolicy_AllowsGuardedOptionalContextAccess()
    {
        SchemaValidator validator = CreateValidator(
            """
            entity User;
            entity Photo;

            action view appliesTo {
                principal: User,
                resource: Photo,
                context: {
                    token?: String,
                }
            };
            """);

        Policy policy = Policy.UnmarshalCedar(
            """
            permit(principal, action, resource)
            when { context has token && context.token == "x" };
            """);

        ValidationResult result = validator.ValidatePolicy("policy0", policy);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void ValidatePolicy_RejectsNonLiteralAttributeAccess()
    {
        SchemaValidator validator = CreateValidator(
            """
            entity User;
            entity Photo;

            action view appliesTo {
                principal: User,
                resource: Photo,
                context: {
                    token: String,
                }
            };
            """);

        Policy policy = Policy.FromAst(
            CedarAst.Permit()
                .When(Variables.Context().AccessNode(Variables.Principal()).Equal(Values.String("x"))));

        ValidationResult result = validator.ValidatePolicy("policy0", policy);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, static error => error.Contains("attribute access requires a string literal attribute name", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidatePolicy_AcceptsCyclicEntityParentSchema()
    {
        SchemaValidator validator = CreateValidator(
            """
            entity Application;
            entity Team in [Team, Application];
            entity User in [Team];
            entity Document;

            action view appliesTo {
                principal: User,
                resource: Document,
                context: {}
            };
            """);

        Policy policy = Policy.UnmarshalCedar(
            """
            permit (
                principal is User,
                action == Action::"view",
                resource is Document
            )
            when { principal in Application::"app" };
            """);

        ValidationResult result = validator.ValidatePolicy("policy0", policy);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void ValidatePolicy_StrictModeRejectsEmptyActionSet()
    {
        SchemaValidator validator = CreateValidator("action view;");
        Policy policy = Policy.UnmarshalCedar("permit(principal, action in [], resource);");

        ValidationResult result = validator.ValidatePolicy("policy0", policy);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, static error => error.Contains("empty set literals are forbidden in policies", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidatePolicy_ReportsInvalidDecimalConstructorInsteadOfThrowing()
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
        Policy policy = Policy.UnmarshalCedar("permit(principal, action, resource) when { decimal(\"922337203685478.0000\") == decimal(\"1.0000\") };");

        ValidationResult result = validator.ValidatePolicy("policy0", policy);

        Assert.False(result.IsValid);
        Assert.Contains(
            result.Errors,
            static error => error.Contains("error during extension function argument validation: failed to parse as a decimal value", StringComparison.Ordinal));
    }

    private static SchemaValidator CreateValidator(string schemaText)
    {
        return new SchemaValidator(SchemaDocument.UnmarshalCedar(schemaText).Resolve());
    }

    private static IEnumerable<ValidationMode> ValidationModes()
    {
        yield return ValidationMode.Strict;
        yield return ValidationMode.Permissive;
    }

    private static void AssertFixturePolicy(string fixture, ValidationMode mode, string policyId, string? expectedError)
    {
        SchemaValidator validator = new(
            SchemaDocument.UnmarshalCedar(SchemaTestData.LoadFixture(fixture + ".cedarschema")).Resolve(),
            mode);
        PolicySet policies = PolicySet.ParseCedar(SchemaTestData.LoadFixture(fixture + ".cedar"));
        Policy? selected = null;
        foreach (KeyValuePair<PolicyId, Policy> entry in policies.All())
        {
            if (string.Equals(entry.Key.Value, policyId, StringComparison.Ordinal))
            {
                selected = entry.Value;
                break;
            }
        }

        Policy policy = Assert.IsType<Policy>(selected);
        ValidationResult result = validator.ValidatePolicy(policyId, policy);
        Assert.Equal(expectedError is null, result.IsValid);
        if (expectedError is null)
        {
            Assert.Empty(result.Errors);
        }
        else
        {
            Assert.Equal(expectedError, Assert.Single(result.Errors));
        }
    }

    private static void AssertFixturePolicyErrors(string fixture, ValidationMode mode, string policyId, string[] expectedErrors)
    {
        SchemaValidator validator = new(
            SchemaDocument.UnmarshalCedar(SchemaTestData.LoadFixture(fixture + ".cedarschema")).Resolve(),
            mode);
        PolicySet policies = PolicySet.ParseCedar(SchemaTestData.LoadFixture(fixture + ".cedar"));
        Policy? selected = null;
        foreach (KeyValuePair<PolicyId, Policy> entry in policies.All())
        {
            if (string.Equals(entry.Key.Value, policyId, StringComparison.Ordinal))
            {
                selected = entry.Value;
                break;
            }
        }

        Policy policy = Assert.IsType<Policy>(selected);
        ValidationResult result = validator.ValidatePolicy(policyId, policy);
        Assert.Equal(expectedErrors.Length == 0, result.IsValid);
        Assert.Equal(
            expectedErrors.OrderBy(static error => error, StringComparer.Ordinal).ToArray(),
            result.Errors.OrderBy(static error => error, StringComparer.Ordinal).ToArray());
    }
}
