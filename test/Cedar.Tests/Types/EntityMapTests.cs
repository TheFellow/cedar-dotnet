using System.Linq;
using System.Text.Json;
using Cedar.Tests.TestSupport;
using Cedar.Types;
using Xunit;

namespace Cedar.Tests.Types;

public sealed class EntityMapTests
{
    [Fact]
    public void EmptyMapHasZeroCount()
    {
        Assert.Empty(new EntityMap());
    }

    [Fact]
    public void TryGetFindsStoredEntity()
    {
        Entity entity = CreateEntity("alice");
        EntityMap map = new([entity]);

        Assert.True(map.TryGet(entity.Uid, out Entity actual));
        Assert.Equal(entity, actual);
    }

    [Fact]
    public void TryGetReturnsFalseForMissingUid()
    {
        EntityMap map = new();

        Assert.False(map.TryGet(new EntityUid(new EntityType("User"), new CedarString("alice")), out _));
    }

    [Fact]
    public void DuplicateUidsUseLastEntity()
    {
        EntityMap map = new([CreateEntity("alice"), CreateEntity("alice") with { Tags = new CedarRecord(new RecordMap { [new CedarString("team")] = new CedarString("platform") }) }]);

        Assert.True(map.TryGet(new EntityUid(new EntityType("User"), new CedarString("alice")), out Entity actual));
        Assert.Equal("platform", ((CedarString)actual.Tags[new CedarString("team")]).Value);
    }

    [Fact]
    public void EnumerationIsSortedByUid()
    {
        EntityMap map = new([CreateEntity("bob"), CreateEntity("alice")]);

        Assert.Equal(["User::\"alice\"", "User::\"bob\""], map.Select(entity => entity.Uid.ToString()).ToArray());
    }

    [Fact]
    public void JsonSerializeUsesEntityArray()
    {
        EntityMap map = new([CreateEntity("alice"), CreateEntity("bob")]);

        string json = CedarJson.SerializeEntityMap(map);

        Assert.StartsWith("[", json);
        Assert.Contains("\"uid\":{\"type\":\"User\",\"id\":\"alice\"}", json);
        Assert.Contains("\"uid\":{\"type\":\"User\",\"id\":\"bob\"}", json);
    }

    [Fact]
    public void JsonDeserializeRoundTripsEntityMap()
    {
        EntityMap expected = new([CreateEntity("alice"), CreateEntity("bob")]);

        EntityMap actual = CedarJson.DeserializeEntityMap(CedarJson.SerializeEntityMap(expected));

        Assert.Equal(expected.Count, actual.Count);
        Assert.True(actual.TryGet(new EntityUid(new EntityType("User"), new CedarString("alice")), out _));
        Assert.True(actual.TryGet(new EntityUid(new EntityType("User"), new CedarString("bob")), out _));
    }

    [Fact]
    public void JsonDeserializePreservesTwoEntities()
    {
        EntityMap actual = CedarJson.DeserializeEntityMap("[{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},\"parents\":[],\"attrs\":{},\"tags\":{}},{\"uid\":{\"type\":\"User\",\"id\":\"bob\"},\"parents\":[],\"attrs\":{},\"tags\":{}}]");

        Assert.Equal(2, actual.Count);
    }

    [Theory]
    [InlineData("[{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},\"parents\":[{\"type\":\"Group\",\"id\":\"admins\"}],\"attrs\":{\"a\":1},\"tags\":{\"t\":2}}]", 1, true, true, true)]
    [InlineData("[{\"uid\":{\"__entity\":{\"type\":\"User\",\"id\":\"alice\"}},\"parents\":[{\"__entity\":{\"type\":\"Group\",\"id\":\"admins\"}}],\"attrs\":{}}]", 1, true, false, false)]
    [InlineData("[{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},\"parents\":[],\"attrs\":{}}]", 1, false, false, false)]
    [InlineData("[{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},\"parents\":[],\"attrs\":{},\"other\":[1,{\"x\":2}]}]", 1, false, false, false)]
    [InlineData("[]", 0, false, false, false)]
    public void JsonDeserializeAcceptsValidEntityMaps(string json, int expectedCount, bool hasParent, bool hasAttribute, bool hasTag)
    {
        EntityMap actual = CedarJson.DeserializeEntityMap(json);

        Assert.Equal(expectedCount, actual.Count);
        if (expectedCount == 0)
        {
            return;
        }

        EntityUid user = new(new EntityType("User"), new CedarString("alice"));
        EntityUid group = new(new EntityType("Group"), new CedarString("admins"));
        CedarRecord attributes = hasAttribute
            ? new CedarRecord(new RecordMap { [new CedarString("a")] = new CedarLong(1) })
            : new CedarRecord();
        CedarRecord tags = hasTag
            ? new CedarRecord(new RecordMap { [new CedarString("t")] = new CedarLong(2) })
            : new CedarRecord();
        Entity expected = new(
            user,
            hasParent ? new EntityUidSet([group]) : new EntityUidSet(),
            attributes,
            tags);

        Assert.True(actual.TryGet(user, out Entity entity));
        Assert.Equal(expected, entity);
    }

    [Fact]
    public void JsonDeserializeNullYieldsEmptyMap()
    {
        EntityMap actual = CedarJson.DeserializeEntityMap("null");

        Assert.NotNull(actual);
        Assert.Empty(actual);
    }

    [Theory]
    [InlineData("[{\"parents\":[],\"attrs\":{}}]")]
    [InlineData("[{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},\"attrs\":{}}]")]
    [InlineData("[{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},\"parents\":[]}]")]
    [InlineData("[{\"UID\":{\"type\":\"User\",\"id\":\"alice\"},\"Parents\":[],\"Attrs\":{}}]")]
    [InlineData("[{\"uid\":null,\"parents\":[],\"attrs\":{}}]")]
    [InlineData("[{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},\"parents\":null,\"attrs\":{}}]")]
    [InlineData("[{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},\"parents\":[],\"attrs\":null}]")]
    [InlineData("[{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},\"parents\":[],\"attrs\":{},\"tags\":null}]")]
    [InlineData("[null]")]
    [InlineData("[1]")]
    [InlineData("[{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},\"uid\":{\"type\":\"User\",\"id\":\"bob\"},\"parents\":[],\"attrs\":{}}]")]
    [InlineData("[{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},\"parents\":[],\"attrs\":{\"a\":1}},{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},\"parents\":[],\"attrs\":{\"a\":2}}]")]
    [InlineData("[{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},\"parents\":[],\"attrs\":{},\"tags\":[]}]")]
    [InlineData("[{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},\"parents\":[],\"attrs\":[]}]")]
    [InlineData("[{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},\"parents\":[],\"attrs\":{},\"other\":[1,}]")]
    [InlineData("[{\"uid\":{\"type\":\"User\",\"id\":\"alice\"},1:2}]")]
    [InlineData("[{\"uid\":{\"type\":\"User\",\"id\":\"alice\"}")]
    [InlineData("{}")]
    public void JsonDeserializeRejectsInvalidEntityMaps(string json)
    {
        Assert.ThrowsAny<JsonException>(() => CedarJson.DeserializeEntityMap(json));
    }

    [Fact]
    public void EntityGetterInterfaceDelegatesToMap()
    {
        IEntityGetter getter = new EntityMap([CreateEntity("alice")]);

        Assert.True(getter.TryGet(new EntityUid(new EntityType("User"), new CedarString("alice")), out _));
    }

    [Fact]
    public void RoundTripPreservesNestedAttributesAndTags()
    {
        Entity entity = CreateEntity("alice") with
        {
            Attributes = new CedarRecord(new RecordMap
            {
                [new CedarString("context")] = new CedarRecord(new RecordMap
                {
                    [new CedarString("ip")] = CedarIpAddress.Parse("10.0.0.1")
                })
            })
        };
        EntityMap expected = new([entity]);

        EntityMap actual = CedarJson.DeserializeEntityMap(CedarJson.SerializeEntityMap(expected));

        Assert.True(actual.TryGet(entity.Uid, out Entity actualEntity));
        Assert.Equal(entity, actualEntity);
    }

    [Fact]
    public void EmptyMapSerializesToEmptyArray()
    {
        Assert.Equal("[]", CedarJson.SerializeEntityMap(new EntityMap()));
    }

    [Fact]
    public void NullMapSerializesToEmptyArray()
    {
        Assert.Equal("[]", JsonSerializer.Serialize<EntityMap>(null!, CedarJson.CreateOptions()));
    }

    [Fact]
    public void ParentReferencesSurviveRoundTrip()
    {
        Entity alice = CreateEntity("alice");
        Entity child = CreateEntity("child") with
        {
            Parents = new EntityUidSet([alice.Uid])
        };
        EntityMap expected = new([alice, child]);

        EntityMap actual = CedarJson.DeserializeEntityMap(CedarJson.SerializeEntityMap(expected));

        Assert.True(actual.TryGet(child.Uid, out Entity actualChild));
        Assert.True(actualChild.Parents.Contains(alice.Uid));
    }

    private static Entity CreateEntity(string id)
    {
        return new(
            new EntityUid(new EntityType("User"), new CedarString(id)),
            new EntityUidSet(),
            new CedarRecord(new RecordMap
            {
                [new CedarString("active")] = new CedarBool(true)
            }),
            new CedarRecord(new RecordMap
            {
                [new CedarString("team")] = new CedarString("infra")
            }));
    }
}
