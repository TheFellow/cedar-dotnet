using System;
using Cedar.Ast;
using Cedar.Core;
using Cedar.Types;
using Xunit;

namespace Cedar.Tests.Types;

public sealed class AnnotationKeyTests
{
    [Theory]
    [InlineData("id")]
    [InlineData("_x9")]
    [InlineData("if")]
    [InlineData("true")]
    [InlineData("__cedar")]
    public void ParseAcceptsIdentifiersIncludingReservedWords(string value)
    {
        AnnotationKey parsed = AnnotationKey.Parse(value);

        Assert.Equal(new AnnotationKey(value), parsed);
        Assert.Equal(value, parsed.Value);
        Assert.True(AnnotationKey.TryParse(value, out AnnotationKey result));
        Assert.Equal(parsed, result);
    }

    [Theory]
    [InlineData("")]
    [InlineData("9id")]
    [InlineData("NS::id")]
    [InlineData("a b")]
    [InlineData("id(\"x\")")]
    [InlineData("id) permit (principal")]
    public void ParseRejectsInvalidAnnotationKeys(string value)
    {
        FormatException exception = Assert.Throws<FormatException>(() => AnnotationKey.Parse(value));

        Assert.Contains("invalid annotation key", exception.Message, StringComparison.Ordinal);
        Assert.False(AnnotationKey.TryParse(value, out AnnotationKey result));
        Assert.Equal(default, result);
        Assert.Equal(string.Empty, result.Value);
    }

    [Fact]
    public void ParseRejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => AnnotationKey.Parse(null!));
        Assert.False(AnnotationKey.TryParse(null, out _));
    }

    [Fact]
    public void IdentConvertsImplicitly()
    {
        AnnotationKey key = new Ident("env");
        AnnotationKey defaultKey = default(Ident);

        Assert.Equal(new AnnotationKey("env"), key);
        Assert.Equal(default, defaultKey);
    }

    [Fact]
    public void DefaultValueHasEmptyText()
    {
        Assert.Equal(default(AnnotationKey), default(AnnotationKey));
        Assert.Equal(string.Empty, default(AnnotationKey).ToString());
    }

    [Fact]
    public void KeywordKeyRoundTripsThroughCedarText()
    {
        Policy policy = Policy.FromAst(CedarAst.Annotation(AnnotationKey.Parse("if"), new CedarString("x")).Permit());

        string cedar = policy.MarshalCedar();
        Policy roundTripped = Policy.UnmarshalCedar(cedar);

        Assert.Contains("@if(\"x\")", cedar, StringComparison.Ordinal);
        Assert.Equal("x", roundTripped.Annotations[AnnotationKey.Parse("if")].Value);
    }
}
