using System;
using Cedar.Types;
using Xunit;

namespace Cedar.Tests.Types;

public sealed class EntityTypeTests
{
    [Theory]
    [InlineData("User")]
    [InlineData("NS::User")]
    [InlineData("A::B::C")]
    [InlineData("_x9")]
    [InlineData("ifx")]
    [InlineData("__cedarx")]
    [InlineData("permit")]
    [InlineData("when")]
    [InlineData("NS::forbid")]
    public void Parse_AcceptsValidEntityTypes(string value)
    {
        EntityType parsed = EntityType.Parse(value);

        Assert.Equal(new EntityType(value), parsed);
        Assert.True(EntityType.TryParse(value, out EntityType result));
        Assert.Equal(parsed, result);
        Assert.Equal(value, parsed.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("9User")]
    [InlineData("User::")]
    [InlineData("::User")]
    [InlineData("NS:::User")]
    [InlineData("NS::if")]
    [InlineData("__cedar")]
    [InlineData("A B")]
    [InlineData("User::\"alice\"")]
    [InlineData("User ) permit ( principal")]
    [InlineData("true")]
    [InlineData("A::is")]
    [InlineData("é")]
    [InlineData("A1::2B")]
    public void Parse_RejectsInvalidEntityTypes(string value)
    {
        FormatException exception = Assert.Throws<FormatException>(() => EntityType.Parse(value));

        Assert.Contains("invalid entity type", exception.Message, StringComparison.Ordinal);
        Assert.False(EntityType.TryParse(value, out EntityType result));
        Assert.Equal(default, result);
    }

    [Fact]
    public void Parse_RejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => EntityType.Parse(null!));
        Assert.False(EntityType.TryParse(null, out _));
    }

    [Fact]
    public void CedarPath_ConvertsExplicitly()
    {
        Assert.Equal(new EntityType("NS::User"), (EntityType)CedarPath.Parse("NS::User"));
    }

    [Fact]
    public void DefaultCedarPath_ConversionThrows()
    {
        Assert.Throws<ArgumentNullException>(() => (EntityType)default(CedarPath));
    }
}
