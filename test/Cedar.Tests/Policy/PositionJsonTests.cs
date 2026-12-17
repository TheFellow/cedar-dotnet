using System;
using System.Text.Json;
using Cedar.Core;
using Xunit;

namespace Cedar.Tests.PolicyApi;

public sealed class PositionJsonTests
{
    [Fact]
    public void MiscasedMemberIgnored()
    {
        Position position = JsonSerializer.Deserialize<Position>("{\"Line\":2}");

        Assert.Equal(new Position(string.Empty, 0, 0, 0), position);
    }

    [Fact]
    public void DuplicateKnownMemberThrows()
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Position>("{\"line\":2,\"line\":3}"));
    }

    [Fact]
    public void DuplicateThrowsEvenWhenOptionsAllowDuplicates()
    {
        var options = new JsonSerializerOptions { AllowDuplicateProperties = true };

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Position>("{\"line\":2,\"line\":3}", options));
    }

    [Fact]
    public void EscapedDuplicateThrows()
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Position>(@"{""\u006cine"":2,""line"":3}"));
    }

    [Fact]
    public void DuplicateUnknownMemberThrows()
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Position>("{\"extra\":1,\"extra\":2}"));
    }

    [Fact]
    public void DuplicateMiscasedMemberThrows()
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Position>("{\"Line\":1,\"Line\":2}"));
    }

    [Fact]
    public void DistinctCaseNamesAreNotDuplicates()
    {
        Position position = JsonSerializer.Deserialize<Position>("{\"Line\":1,\"line\":2}");

        Assert.Equal(2, position.Line);
    }

    [Theory]
    [InlineData("{\"extra\":{\"a\":1,\"a\":2}}")]
    [InlineData("{\"extra\":[{\"a\":1,\"a\":2}]}")]
    public void NestedDuplicateInUnknownMemberThrows(string json)
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Position>(json));
    }

    [Fact]
    public void UnknownMembersIgnored()
    {
        Position position = JsonSerializer.Deserialize<Position>("{\"line\":2,\"extra\":{\"a\":[1,{\"b\":null}]},\"more\":\"x\"}");

        Assert.Equal(new Position(string.Empty, 0, 2, 0), position);
    }

    [Theory]
    [InlineData("{\"line\":\"2\"}")]
    [InlineData("{\"filename\":3}")]
    [InlineData("{\"line\":1.5}")]
    [InlineData("{\"line\":true}")]
    public void WrongTypeThrows(string json)
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Position>(json));
    }

    [Fact]
    public void NullMemberIsZero()
    {
        Position position = JsonSerializer.Deserialize<Position>("{\"filename\":null,\"line\":null}");

        Assert.Equal(new Position(string.Empty, 0, 0, 0), position);
    }

    [Fact]
    public void TopLevelNullThrows()
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Position>("null"));
    }

    [Fact]
    public void WriteUsesLowercaseOrderedNames()
    {
        string json = JsonSerializer.Serialize(new Position("f", 1, 2, 3));

        Assert.Equal("{\"filename\":\"f\",\"offset\":1,\"line\":2,\"column\":3}", json);
    }
}
