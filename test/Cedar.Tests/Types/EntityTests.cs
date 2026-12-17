using System;
using System.Text;
using System.Text.Json;
using Cedar.Tests.TestSupport;
using Cedar.Types;
using Xunit;

namespace Cedar.Tests.Types;

public sealed class EntityTests
{
    [Fact]
    public void ConstructorStoresAllComponents()
    {
        Entity entity = CreateEntity();

        Assert.Equal(new EntityUid(new EntityType("User"), new CedarString("alice")), entity.Uid);
        Assert.Equal(2, entity.Parents.Count);
        Assert.Equal(2, entity.Attributes.Count);
        Assert.Equal(1, entity.Tags.Count);
    }

    [Fact]
    public void EqualEntitiesCompareEqual()
    {
        Assert.Equal(CreateEntity(), CreateEntity());
    }

    [Fact]
    public void EmptyEntitiesCompareEqual()
    {
        Entity empty1 = new(
            new EntityUid(new EntityType(""), new CedarString("")),
            new EntityUidSet(),
            new CedarRecord(),
            new CedarRecord());
        Entity empty2 = new(
            new EntityUid(new EntityType(""), new CedarString("")),
            new EntityUidSet(),
            new CedarRecord(),
            new CedarRecord());

        Assert.Equal(empty1, empty2);
    }

    [Fact]
    public void DifferentUidsAreNotEqual()
    {
        Assert.NotEqual(CreateEntity(), CreateEntity() with
        {
            Uid = new EntityUid(new EntityType("User"), new CedarString("bob"))
        });
    }

    [Fact]
    public void DifferentParentsAreNotEqual()
    {
        Assert.NotEqual(CreateEntity(), CreateEntity() with
        {
            Parents = new EntityUidSet([new EntityUid(new EntityType("Group"), new CedarString("ops"))])
        });
    }

    [Fact]
    public void DifferentAttributesAreNotEqual()
    {
        Assert.NotEqual(CreateEntity(), CreateEntity() with
        {
            Attributes = new CedarRecord(new RecordMap
            {
                [new CedarString("active")] = new CedarBool(false)
            })
        });
    }

    [Fact]
    public void DifferentTagsAreNotEqual()
    {
        Assert.NotEqual(CreateEntity(), CreateEntity() with
        {
            Tags = new CedarRecord(new RecordMap
            {
                [new CedarString("team")] = new CedarString("platform")
            })
        });
    }

    [Fact]
    public void JsonSerializeUsesImplicitUidForms()
    {
        string json = CedarJson.SerializeEntity(CreateEntity());

        Assert.Contains("\"uid\":{\"type\":\"User\",\"id\":\"alice\"}", json);
        Assert.Contains("\"parents\":[{\"type\":\"Group\",\"id\":\"dev\"},{\"type\":\"Group\",\"id\":\"ops\"}]", json);
    }

    [Fact]
    public void JsonDeserializeRoundTripsEntity()
    {
        Entity expected = CreateEntity();

        Entity actual = CedarJson.DeserializeEntity(CedarJson.SerializeEntity(expected));

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void JsonDeserializeRejectsExplicitUidMissingId()
    {
        Assert.Throws<JsonException>(() => CedarJson.DeserializeEntity(
            "{\"uid\":{\"__entity\":{\"type\":\"User\"}},\"parents\":[],\"attrs\":{},\"tags\":{}}"));
    }

    [Fact]
    public void JsonDeserializeRejectsExplicitParentMissingType()
    {
        Assert.Throws<JsonException>(() => CedarJson.DeserializeEntity(
            "{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},\"parents\":[{\"__entity\":{\"id\":\"dev\"}}],\"attrs\":{},\"tags\":{}}"));
    }

    [Theory]
    [InlineData("{\"uid\":{\"type\":\"User\",\"type\":\"User\",\"id\":\"alice\"},\"parents\":[],\"attrs\":{},\"tags\":{}}")]
    [InlineData("{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},\"parents\":[{\"type\":\"Group\",\"id\":\"a\",\"id\":\"b\"}],\"attrs\":{},\"tags\":{}}")]
    public void JsonDeserializeRejectsDuplicateKeysInEntityUid(string json)
    {
        Assert.Throws<JsonException>(() => CedarJson.DeserializeEntity(json));
    }

    [Theory]
    [InlineData("{\"uid\":{\"type\":\"User\",\"id\":\"?\"},\"parents\":[],\"attrs\":{},\"tags\":{}}")]
    [InlineData("{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},\"parents\":[{\"type\":\"Group\",\"id\":\"?\"}],\"attrs\":{},\"tags\":{}}")]
    public void JsonDeserializeRejectsInvalidUtf8InEntityUid(string jsonText)
    {
        byte[] json = Encoding.UTF8.GetBytes(jsonText);
        json[Array.IndexOf(json, (byte)'?')] = 0xFF;

        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<Entity>(json, CedarJson.CreateOptions()));
    }

    [Fact]
    public void JsonTagsSupportEntityUidAndExtensionValues()
    {
        Entity entity = new(
            new EntityUid(new EntityType("User"), new CedarString("alice")),
            new EntityUidSet(),
            new CedarRecord(),
            new CedarRecord(new RecordMap
            {
                [new CedarString("owner")] = new EntityUid(new EntityType("User"), new CedarString("alice")),
                [new CedarString("expires")] = CedarDatetime.Parse("1970-01-01T00:00:00.042Z")
            }));

        Entity actual = CedarJson.DeserializeEntity(CedarJson.SerializeEntity(entity));

        Assert.Equal(entity, actual);
    }

    [Fact]
    public void JsonDeserializeRejectsMissingParents()
    {
        Assert.Throws<JsonException>(() => CedarJson.DeserializeEntity(
            "{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},\"attrs\":{},\"tags\":{}}"));
    }

    [Fact]
    public void JsonDeserializeRejectsMissingAttrs()
    {
        Assert.Throws<JsonException>(() => CedarJson.DeserializeEntity(
            "{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},\"parents\":[]}"));
    }

    [Fact]
    public void JsonDeserializeAllowsMissingTags()
    {
        Entity entity = CedarJson.DeserializeEntity("{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},\"parents\":[],\"attrs\":{}}");

        Assert.Empty(entity.Parents);
        Assert.Empty(entity.Attributes);
        Assert.Empty(entity.Tags);
    }

    [Fact]
    public void JsonDeserializeRejectsDuplicateEntityMember()
    {
        Assert.Throws<JsonException>(() => CedarJson.DeserializeEntity(
            "{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},\"uid\":{\"type\":\"User\",\"id\":\"bob\"},\"attrs\":{}}"));
    }

    [Fact]
    public void EntityWithEmptyTagsRoundTripsCorrectly()
    {
        Entity expected = new(
            new EntityUid(new EntityType("User"), new CedarString("alice")),
            new EntityUidSet(),
            new CedarRecord(),
            new CedarRecord());

        string json = CedarJson.SerializeEntity(expected);

        Assert.Contains("\"tags\":{}", json);

        Entity actual = CedarJson.DeserializeEntity(json);

        Assert.Equal(expected, actual);
        Assert.Equal(new CedarRecord(), actual.Tags);
    }

    [Fact]
    public void AttributesAndTagsRemainIndependent()
    {
        Entity entity = CreateEntity();

        Assert.NotEqual(entity.Attributes, entity.Tags);
    }

    [Fact]
    public void JsonSerializeParentsInConsistentOrder()
    {
        Entity entity = new(
            new EntityUid(new EntityType("FooType"), new CedarString("1")),
            new EntityUidSet(
            [
                new EntityUid(new EntityType("BazType"), new CedarString("1")),
                new EntityUid(new EntityType("BarType"), new CedarString("2")),
                new EntityUid(new EntityType("BarType"), new CedarString("1")),
                new EntityUid(new EntityType("QuuxType"), new CedarString("30")),
                new EntityUid(new EntityType("QuuxType"), new CedarString("3"))
            ]),
            new CedarRecord(),
            new CedarRecord());

        string json = CedarJson.SerializeEntity(entity);

        Assert.Contains("\"parents\":[{\"type\":\"BarType\",\"id\":\"1\"},{\"type\":\"BarType\",\"id\":\"2\"},{\"type\":\"BazType\",\"id\":\"1\"},{\"type\":\"QuuxType\",\"id\":\"3\"},{\"type\":\"QuuxType\",\"id\":\"30\"}]", json);
    }

    [Theory]
    [InlineData("attrs", "{\"__entity\":{\"type\":\"User\",\"id\":\"bob\"}}")]
    [InlineData("attrs", "{\"__extn\":{\"fn\":\"ip\",\"arg\":\"1.2.3.4\"}}")]
    [InlineData("attrs", "{\"__extn\":{\"fn\":\"unknown\",\"arg\":\"x\"}}")]
    [InlineData("tags", "{\"__entity\":{\"type\":\"User\",\"id\":\"bob\"}}")]
    [InlineData("tags", "{\"__extn\":{\"fn\":\"ip\",\"arg\":\"1.2.3.4\"}}")]
    [InlineData("tags", "{\"__extn\":{\"fn\":\"unknown\",\"arg\":\"x\"}}")]
    public void JsonDeserializeRejectsNonRecordAttributesAndTags(string propertyName, string value)
    {
        string attributes = propertyName == "attrs" ? value : "{}";
        string tags = propertyName == "tags" ? value : "{}";
        string json = "{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},\"parents\":[],\"attrs\":"
            + attributes + ",\"tags\":" + tags + "}";

        Assert.Throws<JsonException>(() => CedarJson.DeserializeEntity(json));
    }

    [Fact]
    public void JsonDeserializeAttributesWithSentinelAndExtraMemberRemainRecord()
    {
        Entity entity = CedarJson.DeserializeEntity(
            "{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},\"parents\":[],"
            + "\"attrs\":{\"__entity\":{\"type\":\"User\",\"id\":\"alice\"},\"x\":1},\"tags\":{}}");

        Assert.Equal(2, entity.Attributes.Count);
    }

    [Fact]
    public void JsonDeserializeRejectsDuplicateAttributeKeys()
    {
        Assert.Throws<JsonException>(() => CedarJson.DeserializeEntity(
            "{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},\"parents\":[],\"attrs\":{\"a\":1,\"a\":2},\"tags\":{}}"));
    }

    private static Entity CreateEntity()
    {
        return new(
            new EntityUid(new EntityType("User"), new CedarString("alice")),
            new EntityUidSet(
            [
                new EntityUid(new EntityType("Group"), new CedarString("ops")),
                new EntityUid(new EntityType("Group"), new CedarString("dev"))
            ]),
            new CedarRecord(new RecordMap
            {
                [new CedarString("active")] = new CedarBool(true),
                [new CedarString("age")] = new CedarLong(42)
            }),
            new CedarRecord(new RecordMap
            {
                [new CedarString("team")] = new CedarString("infra")
            }));
    }
}
