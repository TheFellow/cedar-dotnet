using System;
using Cedar.Types;
using Xunit;

namespace Cedar.Tests.Types;

public sealed class CedarPathTests
{
    [Fact]
    public void FromSegments_JoinsWithDoubleColon()
    {
        CedarPath path = CedarPath.FromSegments(["X", "Y"]);

        Assert.Equal(new CedarPath("X::Y"), path);
    }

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
    public void Parse_AcceptsValidPaths(string value)
    {
        CedarPath parsed = CedarPath.Parse(value);

        Assert.Equal(new CedarPath(value), parsed);
        Assert.True(CedarPath.TryParse(value, out CedarPath result));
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
    public void Parse_RejectsInvalidPaths(string value)
    {
        FormatException exception = Assert.Throws<FormatException>(() => CedarPath.Parse(value));

        Assert.Contains("invalid path", exception.Message, StringComparison.Ordinal);
        Assert.False(CedarPath.TryParse(value, out CedarPath result));
        Assert.Equal(default, result);
    }

    [Fact]
    public void Parse_RejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => CedarPath.Parse(null!));
        Assert.False(CedarPath.TryParse(null, out _));
    }
}
