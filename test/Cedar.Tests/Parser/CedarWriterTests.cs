using System.Collections.Immutable;
using Cedar.Ast;
using Cedar.Ast.Internal;
using Cedar.Core;
using Cedar.Core.Internal.Parser;
using Cedar.Types;
using Xunit;

namespace Cedar.Tests.Parser;

public sealed class CedarWriterTests
{
    [Fact]
    public void WriteSimplePolicy()
    {
        PolicyAst policy = new(
            Effect.Permit,
            new ScopeAll(),
            new ScopeAll(),
            new ScopeAll(),
            ImmutableArray<INode>.Empty,
            ImmutableArray<Annotation>.Empty,
            new Position(string.Empty, 0, 1, 1));

        Assert.Equal("permit(principal, action, resource);", CedarWriter.Write(policy));
    }

    [Fact]
    public void WritePolicyWithAnnotations()
    {
        PolicyAst policy = new(
            Effect.Permit,
            new ScopeAll(),
            new ScopeAll(),
            new ScopeAll(),
            ImmutableArray<INode>.Empty,
            ImmutableArray.Create(new Annotation(new Ident("env"), new CedarString("prod"))),
            new Position(string.Empty, 0, 1, 1));

        Assert.Equal("@env(\"prod\")\npermit(principal, action, resource);", CedarWriter.Write(policy));
    }

    [Fact]
    public void BareAnnotationRoundTripsToExplicitEmptyValue()
    {
        PolicyAst policy = ParseSingle("@foo\npermit(principal, action, resource);");

        Assert.Equal("@foo(\"\")\npermit(principal, action, resource);", CedarWriter.Write(policy));
    }

    [Fact]
    public void WriteScopeVariants()
    {
        PolicyAst eq = ParseSingle("permit(principal == User::\"a\", action, resource);");
        PolicyAst @in = ParseSingle("permit(principal, action in Action::\"read\", resource);");
        PolicyAst inSet = ParseSingle("permit(principal, action in [Action::\"read\", Action::\"write\"], resource);");
        PolicyAst isScope = ParseSingle("permit(principal, action, resource is Doc);");
        PolicyAst isIn = ParseSingle("permit(principal, action, resource is Doc in Folder::\"x\");");

        Assert.Equal("permit(principal == User::\"a\", action, resource);", CedarWriter.Write(eq));
        Assert.Equal("permit(principal, action in Action::\"read\", resource);", CedarWriter.Write(@in));
        Assert.Equal("permit(principal, action in [Action::\"read\", Action::\"write\"], resource);", CedarWriter.Write(inSet));
        Assert.Equal("permit(principal, action, resource is Doc);", CedarWriter.Write(isScope));
        Assert.Equal("permit(principal, action, resource is Doc in Folder::\"x\");", CedarWriter.Write(isIn));
    }

    [Fact]
    public void WriteConditionsUseTwoSpaceIndentation()
    {
        PolicyAst policy = ParseSingle("permit(principal, action, resource) when { true } unless { false };");

        Assert.Equal(
            "permit(principal, action, resource)\n  when { true }\n  unless { false };",
            CedarWriter.Write(policy));
    }

    [Theory]
    [InlineData(
        "permit(principal, action, resource) when { --0 };",
        "permit(principal, action, resource)\n  when { -(0) };",
        0L,
        false)]
    [InlineData(
        "permit(principal, action, resource) when { -(5) };",
        "permit(principal, action, resource)\n  when { -(5) };",
        5L,
        false)]
    [InlineData(
        "permit(principal, action, resource) when { -(-1) };",
        "permit(principal, action, resource)\n  when { -(-1) };",
        -1L,
        false)]
    [InlineData(
        "permit(principal, action, resource) when { !--1 };",
        "permit(principal, action, resource)\n  unless { -(-1) };",
        -1L,
        true)]
    public void NegateOfLongLiteralWritesParenthesized(string source, string expectedWritten, long expectedValue, bool expectedNot)
    {
        PolicyAst policy = ParseSingle(source);
        AssertNegatedLongCondition(policy, expectedValue, expectedNot);

        string written = CedarWriter.Write(policy);
        Assert.Equal(expectedWritten, written);

        PolicyAst reparsed = ParseSingle(written);
        AssertNegatedLongCondition(reparsed, expectedValue, expectedNot);
        Assert.Equal(written, CedarWriter.Write(reparsed));
    }

    [Theory]
    [InlineData(
        "permit(principal, action, resource) when { -context };",
        "permit(principal, action, resource)\n  when { -context };")]
    [InlineData(
        "permit(principal, action, resource) when { -(2 + 3) };",
        "permit(principal, action, resource)\n  when { -(2 + 3) };")]
    public void NegateOfNonLongWritesAsBefore(string source, string expectedWritten)
    {
        PolicyAst policy = ParseSingle(source);

        Assert.Equal(expectedWritten, CedarWriter.Write(policy));
    }

    [Fact]
    public void WriteParenthesizesWhenNeededForSubtraction()
    {
        INode expression = new NodeSub(new NodeValue(new CedarLong(1)), new NodeSub(new NodeValue(new CedarLong(2)), new NodeValue(new CedarLong(3))));
        PolicyAst policy = BuildPolicy(expression);

        Assert.Equal(
            "permit(principal, action, resource)\n  when { 1 - (2 - 3) };",
            CedarWriter.Write(policy));
    }

    [Fact]
    public void WriteEntityUidExpression()
    {
        PolicyAst policy = ParseSingle("permit(principal, action, resource) when { User::\"alice\" };");

        Assert.Equal(
            "permit(principal, action, resource)\n  when { User::\"alice\" };",
            CedarWriter.Write(policy));
    }

    [Fact]
    public void WriteAccessWithQuotedAttribute()
    {
        INode expression = new NodeAccess(new NodeVariable(new CedarString("context")), new NodeValue(new CedarString("not valid")));
        PolicyAst policy = BuildPolicy(expression);

        Assert.Equal(
            "permit(principal, action, resource)\n  when { context[\"not valid\"] };",
            CedarWriter.Write(policy));
    }

    [Fact]
    public void WriteHasWithQuotedAttribute()
    {
        INode expression = new NodeHas(new NodeVariable(new CedarString("context")), new CedarString("if"));
        PolicyAst policy = BuildPolicy(expression);

        Assert.Equal(
            "permit(principal, action, resource)\n  when { context has \"if\" };",
            CedarWriter.Write(policy));
    }

    [Fact]
    public void WriteAccessWithReservedKeyword()
    {
        INode expression = new NodeAccess(new NodeVariable(new CedarString("context")), new NodeValue(new CedarString("true")));
        PolicyAst policy = BuildPolicy(expression);

        Assert.Equal(
            "permit(principal, action, resource)\n  when { context[\"true\"] };",
            CedarWriter.Write(policy));
    }

    [Fact]
    public void WriteAccessWithEmptyString()
    {
        INode expression = new NodeAccess(new NodeVariable(new CedarString("context")), new NodeValue(new CedarString(string.Empty)));
        PolicyAst policy = BuildPolicy(expression);

        Assert.Equal(
            "permit(principal, action, resource)\n  when { context[\"\"] };",
            CedarWriter.Write(policy));
    }

    [Fact]
    public void WriteAccessWithExpressionAttribute()
    {
        INode expression = new NodeAccess(
            new NodeVariable(new CedarString("resource")),
            new NodeAccess(new NodeVariable(new CedarString("context")), new NodeValue(new CedarString("resourceField"))));
        PolicyAst policy = BuildPolicy(expression);

        Assert.Equal(
            "permit(principal, action, resource)\n  when { resource[context.resourceField] };",
            CedarWriter.Write(policy));
    }

    [Fact]
    public void WriteMultiplePolicies()
    {
        PolicyAst first = ParseSingle("permit(principal, action, resource);");
        PolicyAst second = ParseSingle("forbid(principal, action, resource);");

        Assert.Equal(
            "permit(principal, action, resource);\n\nforbid(principal, action, resource);",
            CedarWriter.Write([first, second]));
    }

    [Fact]
    public void WriteExtensionCall()
    {
        PolicyAst policy = ParseSingle("permit(principal, action, resource) when { decimal(\"1.0\") };");

        Assert.Equal(
            "permit(principal, action, resource)\n  when { decimal(\"1.0\") };",
            CedarWriter.Write(policy));
    }

    [Fact]
    public void WriteParenthesizesRightOperandOfOrForAssociativity()
    {
        INode expression = new NodeOr(
            new NodeValue(new CedarBool(true)),
            new NodeOr(
                new NodeValue(new CedarBool(false)),
                new NodeValue(new CedarBool(true))));
        PolicyAst policy = BuildPolicy(expression);

        Assert.Equal(
            "permit(principal, action, resource)\n  when { true || (false || true) };",
            CedarWriter.Write(policy));
    }

    [Fact]
    public void WriteParenthesizesRightOperandOfAndForAssociativity()
    {
        INode expression = new NodeAnd(
            new NodeValue(new CedarBool(true)),
            new NodeAnd(
                new NodeValue(new CedarBool(false)),
                new NodeValue(new CedarBool(true))));
        PolicyAst policy = BuildPolicy(expression);

        Assert.Equal(
            "permit(principal, action, resource)\n  when { true && (false && true) };",
            CedarWriter.Write(policy));
    }

    [Fact]
    public void WriteParenthesizesRightOperandOfMultForAssociativity()
    {
        INode expression = new NodeMult(
            new NodeValue(new CedarLong(1)),
            new NodeMult(
                new NodeValue(new CedarLong(2)),
                new NodeValue(new CedarLong(3))));
        PolicyAst policy = BuildPolicy(expression);

        Assert.Equal(
            "permit(principal, action, resource)\n  when { 1 * (2 * 3) };",
            CedarWriter.Write(policy));
    }

    [Fact]
    public void WriteParenthesizesRightOperandOfAddForAssociativity()
    {
        INode expression = new NodeAdd(
            new NodeValue(new CedarLong(1)),
            new NodeAdd(
                new NodeValue(new CedarLong(2)),
                new NodeValue(new CedarLong(3))));
        PolicyAst policy = BuildPolicy(expression);

        Assert.Equal(
            "permit(principal, action, resource)\n  when { 1 + (2 + 3) };",
            CedarWriter.Write(policy));
    }

    [Fact]
    public void WriteAddWithSubOnRightParenthesizes()
    {
        INode expression = new NodeAdd(
            new NodeValue(new CedarLong(1)),
            new NodeSub(
                new NodeValue(new CedarLong(2)),
                new NodeValue(new CedarLong(3))));
        PolicyAst policy = BuildPolicy(expression);

        Assert.Equal(
            "permit(principal, action, resource)\n  when { 1 + (2 - 3) };",
            CedarWriter.Write(policy));
    }

    private static PolicyAst ParseSingle(string source)
    {
        PolicyAst[] policies = CedarParser.ParsePolicies(source);
        return Assert.Single(policies);
    }

    private static void AssertNegatedLongCondition(PolicyAst policy, long expectedValue, bool expectedNot)
    {
        INode condition = Assert.Single(policy.Conditions);
        if (expectedNot)
        {
            NodeNot not = Assert.IsType<NodeNot>(condition);
            condition = not.Arg;
        }

        NodeNegate negate = Assert.IsType<NodeNegate>(condition);
        NodeValue value = Assert.IsType<NodeValue>(negate.Arg);
        Assert.Equal(new CedarLong(expectedValue), Assert.IsType<CedarLong>(value.Value));
    }

    private static PolicyAst BuildPolicy(INode expression)
    {
        return new PolicyAst(
            Effect.Permit,
            new ScopeAll(),
            new ScopeAll(),
            new ScopeAll(),
            ImmutableArray.Create(expression),
            ImmutableArray<Annotation>.Empty,
            new Position(string.Empty, 0, 1, 1));
    }
}
