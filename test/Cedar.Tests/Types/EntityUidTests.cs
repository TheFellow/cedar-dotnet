using System;
using System.Text;
using System.Text.Json;
using Cedar.Core.Internal.Json;
using Cedar.Tests.TestSupport;
using Cedar.Types;
using Xunit;

namespace Cedar.Tests.Types;

public sealed class EntityUidTests
{
    [Fact]
    public void ConstructorStoresTypeAndId()
    {
        EntityUid uid = new(new EntityType("User"), new CedarString("alice"));

        Assert.Equal("User", uid.Type.Value);
        Assert.Equal("alice", uid.Id.Value);
    }

    [Fact]
    public void MarshalCedarFormatsSimpleUid()
    {
        EntityUid uid = new(new EntityType("User"), new CedarString("alice"));

        Assert.Equal("User::\"alice\"", uid.MarshalCedar());
    }

    [Fact]
    public void MarshalCedarFormatsNamespacedType()
    {
        EntityUid uid = new(new EntityType("namespace::type"), new CedarString("id"));

        Assert.Equal("namespace::type::\"id\"", uid.MarshalCedar());
    }

    [Fact]
    public void MarshalCedarEscapesIdentifierText()
    {
        EntityUid uid = new(new EntityType("User"), new CedarString("a\"b"));

        Assert.Equal("User::\"a\\\"b\"", uid.MarshalCedar());
    }

    [Fact]
    public void DifferentIdsAreNotEqual()
    {
        Assert.NotEqual(
            new EntityUid(new EntityType("User"), new CedarString("alice")),
            new EntityUid(new EntityType("User"), new CedarString("bob")));
    }

    [Theory]
    [InlineData("\u0007", @"T::""\u{7}""")]
    [InlineData("\u0008", @"T::""\u{8}""")]
    [InlineData("\u000C", @"T::""\u{c}""")]
    [InlineData("\u000B", @"T::""\u{b}""")]
    public void MarshalCedarEscapesControlCharsWithCedarSyntax(string id, string expected)
    {
        EntityUid uid = new(new EntityType("T"), new CedarString(id));

        Assert.Equal(expected, uid.MarshalCedar());
    }

    [Fact]
    public void EqualValuesAreEqual()
    {
        Assert.Equal(new EntityUid(new EntityType("User"), new CedarString("alice")), new EntityUid(new EntityType("User"), new CedarString("alice")));
    }

    [Fact]
    public void DifferentTypesAreNotEqual()
    {
        Assert.NotEqual(new EntityUid(new EntityType("User"), new CedarString("alice")), new EntityUid(new EntityType("Action"), new CedarString("alice")));
    }

    [Fact]
    public void HashCodeIsStable()
    {
        EntityUid uid = new(new EntityType("User"), new CedarString("alice"));

        Assert.Equal(uid.GetHashCode(), uid.GetHashCode());
    }

    [Fact]
    public void DeserializeReadsExplicitEntityForm()
    {
        EntityUid uid = CedarJson.DeserializeEntityUid("{\"__entity\":{\"type\":\"User\",\"id\":\"alice\"}}");

        Assert.Equal(new EntityUid(new EntityType("User"), new CedarString("alice")), uid);
    }

    [Fact]
    public void DeserializeReadsImplicitEntityForm()
    {
        EntityUid uid = CedarJson.DeserializeEntityUid("{\"type\":\"User\",\"id\":\"alice\"}");

        Assert.Equal(new EntityUid(new EntityType("User"), new CedarString("alice")), uid);
    }

    [Theory]
    [InlineData("{ \"__entity\": { \"Type\": \"Type\", \"ID\": \"id\" } }")]
    [InlineData("{ \"__entity\": { \"type\": \"Type\" } }")]
    [InlineData("{ \"__entity\": { \"id\": \"id\" } }")]
    [InlineData("{ \"__entity\": {} }")]
    [InlineData("{ \"__entity\": null }")]
    [InlineData("{ \"__entity\": { \"type\": \"Type\", \"id\": 123 } }")]
    [InlineData("{ \"__ENTITY\": { \"type\": \"Type\", \"id\": \"id\" } }")]
    [InlineData("{ \"Type\": \"Type\", \"ID\": \"id\" }")]
    [InlineData("{ \"type\": \"Type\" }")]
    [InlineData("{ \"id\": \"id\" }")]
    public void DeserializeRejectsEntityUidMissingStringTypeOrId(string json)
    {
        Assert.Throws<JsonException>(() => CedarJson.DeserializeEntityUid(json));
    }

    [Theory]
    [InlineData("{ \"type\": \"Type\", \"type\": \"Type\", \"id\": \"id\" }")]
    [InlineData("{\"__entity\":{\"type\":\"T\",\"id\":\"a\",\"id\":\"b\"}}")]
    [InlineData("{\"__entity\":{\"type\":\"T\",\"id\":\"a\"},\"__entity\":{\"type\":\"T\",\"id\":\"b\"}}")]
    public void DeserializeRejectsDuplicateKeys(string json)
    {
        Assert.Throws<JsonException>(() => CedarJson.DeserializeEntityUid(json));
    }

    [Fact]
    public void DeserializeRejectsInvalidUtf8()
    {
        byte[] json = Encoding.UTF8.GetBytes("{\"type\":\"Type\",\"id\":\"?\"}");
        json[Array.IndexOf(json, (byte)'?')] = 0xFF;

        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<EntityUid>(json, CedarJson.CreateOptions()));
    }

    [Fact]
    public void SerializeUsesExplicitEntityForm()
    {
        EntityUid uid = new(new EntityType("User"), new CedarString("alice"));

        Assert.Equal("{\"__entity\":{\"type\":\"User\",\"id\":\"alice\"}}", CedarJson.SerializeEntityUid(uid));
    }

    [Fact]
    public void ValueConverterReadsEntityUidIntoCedarData()
    {
        ICedarData actual = CedarJson.DeserializeData("{\"__entity\":{\"type\":\"User\",\"id\":\"alice\"}}");

        Assert.Equal(new EntityUid(new EntityType("User"), new CedarString("alice")), Assert.IsType<EntityUid>(actual));
    }

    [Fact]
    public void ValueConverterRejectsDuplicateKeysInExplicitEntity()
    {
        Assert.Throws<JsonException>(() =>
            CedarJson.DeserializeData("{\"__entity\":{\"type\":\"User\",\"id\":\"a\",\"id\":\"b\"}}"));
    }

    [Fact]
    public void ValueConverterReadsImplicitEntityFormAsRecord()
    {
        ICedarData actual = CedarJson.DeserializeData("{\"type\":\"User\",\"id\":\"alice\"}");

        CedarRecord record = Assert.IsType<CedarRecord>(actual);
        Assert.Equal(new CedarString("User"), Assert.IsType<CedarString>(record[new CedarString("type")]));
        Assert.Equal(new CedarString("alice"), Assert.IsType<CedarString>(record[new CedarString("id")]));
    }

    [Fact]
    public void ValueConverterReadsExplicitEntityMissingIdAsRecord()
    {
        ICedarData actual = CedarJson.DeserializeData("{\"__entity\":{\"type\":\"User\"}}");

        CedarRecord outer = Assert.IsType<CedarRecord>(actual);
        CedarRecord inner = Assert.IsType<CedarRecord>(outer[new CedarString("__entity")]);
        Assert.Equal(new CedarString("User"), Assert.IsType<CedarString>(inner[new CedarString("type")]));
        Assert.False(inner.TryGetValue(new CedarString("id"), out _));
    }

    [Fact]
    public void ValueConverterReadsMiscasedExplicitEntityAsRecord()
    {
        ICedarData actual = CedarJson.DeserializeData("{\"__entity\":{\"Type\":\"User\",\"ID\":\"alice\"}}");

        CedarRecord outer = Assert.IsType<CedarRecord>(actual);
        CedarRecord inner = Assert.IsType<CedarRecord>(outer[new CedarString("__entity")]);
        Assert.Equal(new CedarString("User"), Assert.IsType<CedarString>(inner[new CedarString("Type")]));
        Assert.Equal(new CedarString("alice"), Assert.IsType<CedarString>(inner[new CedarString("ID")]));
    }

    [Fact]
    public void EntityUidCanRoundTripInsideSet()
    {
        EntityUid uid = new(new EntityType("User"), new CedarString("alice"));
        CedarSet set = new(uid);

        ICedarData actual = CedarJson.DeserializeData(CedarJson.SerializeData(set));

        CedarAssert.Equal(set, Assert.IsType<CedarSet>(actual));
    }

    [Fact]
    public void ToStringMatchesMarshalCedar()
    {
        EntityUid uid = new(new EntityType("User"), new CedarString("alice"));

        Assert.Equal(uid.MarshalCedar(), uid.ToString());
    }

    [Fact]
    public void TryParseCedar_SimpleUid()
    {
        Assert.True(EntityUid.TryParseCedar("User::\"alice\"", out EntityUid? result));
        Assert.Equal(new EntityUid(new EntityType("User"), new CedarString("alice")), result);
    }

    [Fact]
    public void ParseCedar_AcceptsUnderscoresInUnicodeEscape()
    {
        EntityUid result = EntityUid.ParseCedar("User::\"\\u{4_1}\"");

        Assert.Equal(new EntityUid(new EntityType("User"), new CedarString("A")), result);
    }

    [Fact]
    public void TryParseCedar_RejectsLeadingUnderscoreInUnicodeEscape()
    {
        Assert.False(EntityUid.TryParseCedar("User::\"\\u{_41}\"", out EntityUid? result));
        Assert.Null(result);
    }

    [Fact]
    public void TryParseCedar_NamespacedType()
    {
        Assert.True(EntityUid.TryParseCedar("Namespace::Type::\"id\"", out EntityUid? result));
        Assert.Equal("Namespace::Type", result!.Type.Value);
        Assert.Equal("id", result.Id.Value);
    }

    [Fact]
    public void TryParseCedar_IdContainingDoubleColon()
    {
        Assert.True(EntityUid.TryParseCedar("X::Y::\"asdf::\"", out EntityUid? result));
        Assert.Equal("X::Y", result!.Type.Value);
        Assert.Equal("asdf::", result.Id.Value);
    }

    [Theory]
    [InlineData("User::\"alice\"")]
    [InlineData("Namespace::Type::\"id\"")]
    [InlineData("X::Y::\"asdf::\"")]
    [InlineData("Search::Algorithm::\"A*\"")]
    [InlineData("Super::\"*\"")]
    [InlineData("namespace::type::\"\"")]
    public void TryParseCedar_RoundTrip(string input)
    {
        Assert.True(EntityUid.TryParseCedar(input, out EntityUid? parsed));
        Assert.True(EntityUid.TryParseCedar(parsed!.MarshalCedar(), out EntityUid? reparsed));
        Assert.Equal(parsed, reparsed);
    }

    [Theory]
    [InlineData("namespace::type", "id", @"namespace::type::""id""")]
    [InlineData("namespace::type", "", @"namespace::type::""""")]
    [InlineData("X::Y", "abc::", @"X::Y::""abc::""")]
    [InlineData("Search::Algorithm", "A*", @"Search::Algorithm::""A*""")]
    [InlineData("Super", "*", @"Super::""*""")]
    [InlineData("T", @"a""b", @"T::""a\""b""")]
    [InlineData("T", @"""", @"T::""\""""")]
    [InlineData("T", @"x\", @"T::""x\\""")]
    [InlineData("T", @"\""", @"T::""\\\""""")]
    public void MarshalCedar_RoundTripsThroughTryParseCedar(string type, string id, string text)
    {
        EntityUid expected = new(new EntityType(type), new CedarString(id));

        Assert.Equal(text, expected.MarshalCedar());
        Assert.True(EntityUid.TryParseCedar(text, out EntityUid? actual));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("Type::id")]
    [InlineData("Type\"id\"")]
    [InlineData("Type::id\"")]
    [InlineData("Type::\"id")]
    [InlineData("")]
    [InlineData("\"id\"")]
    [InlineData("::\"id\"")]
    [InlineData("Type::\"")]
    [InlineData(@"Type::""\u00ab""")]
    [InlineData("A B::\"id\"")]
    [InlineData("A::::B::\"id\"")]
    [InlineData("A::if::\"id\"")]
    [InlineData("A::\"x\"y\"")]
    [InlineData("A::\"x\" \"y\"")]
    [InlineData("A::\"\"\"\"")]
    [InlineData(@"A::""x\\""y""")]
    [InlineData(@"A::""x\""")]
    [InlineData("A::\"x\", action, resource ); permit ( principal == A::\"id\"")]
    [InlineData("A")]
    [InlineData("A::")]
    [InlineData("\"id\"::A")]
    [InlineData("A:\"id\"")]
    [InlineData("A::\"x\"::B")]
    [InlineData("__cedar::A::\"id\"")]
    [InlineData(@"A::""\u{D800}""")]
    [InlineData("A::\"id\" /*")]
    [InlineData("A: :\"id\"")]
    public void TryParseCedar_RejectsInvalidInput(string input)
    {
        Assert.False(EntityUid.TryParseCedar(input, out EntityUid? result));
        Assert.Null(result);
    }

    [Theory]
    [InlineData("A::B::\"id\"")]
    [InlineData(" A :: B :: \"id\" ")]
    [InlineData("A::\nB::\n\"id\"\n")]
    [InlineData("/* c */ A::B::\"id\" // c")]
    public void TryParseCedar_AllowsWhitespaceAndComments(string input)
    {
        Assert.True(EntityUid.TryParseCedar(input, out EntityUid? actual));
        Assert.Equal(new EntityUid(new EntityType("A::B"), new CedarString("id")), actual);
    }

    [Theory]
    [InlineData("permit::\"x\"", "permit")]
    [InlineData("A::when::\"x\"", "A::when")]
    [InlineData("forbid::unless::\"x\"", "forbid::unless")]
    public void TryParseCedar_AllowsNonReservedPolicyKeywords(string input, string expectedType)
    {
        Assert.True(EntityUid.TryParseCedar(input, out EntityUid? actual));
        Assert.Equal(expectedType, actual!.Type.Value);
    }

    [Theory]
    [InlineData("true")]
    [InlineData("false")]
    [InlineData("if")]
    [InlineData("then")]
    [InlineData("else")]
    [InlineData("in")]
    [InlineData("like")]
    [InlineData("has")]
    [InlineData("is")]
    [InlineData("__cedar")]
    public void TryParseCedar_RejectsReservedIdentifiers(string reserved)
    {
        Assert.False(EntityUid.TryParseCedar($"{reserved}::\"id\"", out EntityUid? firstResult));
        Assert.Null(firstResult);
        Assert.False(EntityUid.TryParseCedar($"A::{reserved}::\"id\"", out EntityUid? nestedResult));
        Assert.Null(nestedResult);
    }

    [Fact]
    public void ParseCedar_ThrowsOnInvalidInput()
    {
        Assert.Throws<FormatException>(() => EntityUid.ParseCedar("Type::id"));
    }
}
