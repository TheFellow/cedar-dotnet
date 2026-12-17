using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using Cedar.Tests.TestSupport;
using Cedar.Types;
using Xunit;

namespace Cedar.Tests.Json;

public sealed class ValueJsonTests
{
    [Fact]
    public void Deserialize_RecordWithLiteralEntitySentinelKey_IsRecord()
    {
        ICedarData value = CedarJson.DeserializeData("{\"__entity\":\"literal\"}");

        CedarRecord record = Assert.IsType<CedarRecord>(value);
        Assert.True(record.TryGetValue(new CedarString("__entity"), out ICedarData actual));
        Assert.Equal(new CedarString("literal"), Assert.IsType<CedarString>(actual));
    }

    [Fact]
    public void Deserialize_RecordWithLiteralExtensionSentinelKey_IsRecord()
    {
        ICedarData value = CedarJson.DeserializeData("{\"__extn\":\"literal\"}");

        CedarRecord record = Assert.IsType<CedarRecord>(value);
        Assert.True(record.TryGetValue(new CedarString("__extn"), out ICedarData actual));
        Assert.Equal(new CedarString("literal"), Assert.IsType<CedarString>(actual));
    }

    [Fact]
    public void Deserialize_RecordWithInvalidExtensionPayload_IsRecord()
    {
        ICedarData value = CedarJson.DeserializeData("{\"__extn\":{\"fn\":1,\"arg\":2}}\n");

        CedarRecord record = Assert.IsType<CedarRecord>(value);
        Assert.True(record.TryGetValue(new CedarString("__extn"), out ICedarData actual));
        Assert.IsType<CedarRecord>(actual);
    }

    [Fact]
    public void Serialize_RecordWithBothReservedKeys_Throws()
    {
        CedarRecord original = new(new RecordMap
        {
            [new CedarString("__entity")] = new CedarString("entity-literal"),
            [new CedarString("__extn")] = new CedarString("extn-literal")
        });

        Assert.ThrowsAny<JsonException>(() => CedarJson.SerializeData(original));
    }

    [Fact]
    public void Deserialize_ExplicitEntitySentinel_IsEntityUid()
    {
        ICedarData value = CedarJson.DeserializeData("{\"__entity\":{\"type\":\"User\",\"id\":\"alice\"}}\n");

        EntityUid uid = Assert.IsType<EntityUid>(value);
        Assert.Equal(new EntityType("User"), uid.Type);
        Assert.Equal(new CedarString("alice"), uid.Id);
    }

    [Fact]
    public void Deserialize_ExplicitExtensionSentinel_IsExtensionValue()
    {
        ICedarData value = CedarJson.DeserializeData("{\"__extn\":{\"fn\":\"ip\",\"arg\":\"10.0.0.1\"}}\n");

        Assert.Equal(CedarIpAddress.Parse("10.0.0.1"), Assert.IsType<CedarIpAddress>(value));
    }

    [Fact]
    public void Deserialize_ImplicitExtensionObject_IsExtensionValue()
    {
        ICedarData value = CedarJson.DeserializeData("{\"fn\":\"decimal\",\"arg\":\"1.23\"}");

        Assert.Equal(CedarDecimal.Parse("1.23"), Assert.IsType<CedarDecimal>(value));
    }

    [Fact]
    public void Deserialize_InvalidExtensionFunction_Throws()
    {
        Assert.Throws<JsonException>(() => CedarJson.DeserializeData("{\"__extn\":{\"fn\":\"nope\",\"arg\":\"x\"}}"));
    }

    [Fact]
    public void Deserialize_EntitySentinelWithExtraMembers_IsRecord()
    {
        ICedarData value = CedarJson.DeserializeData(
            "{\"__entity\":{\"type\":\"User\",\"id\":\"alice\"},\"extra\":\"stuff\"}");

        CedarRecord record = Assert.IsType<CedarRecord>(value);
        Assert.Equal(2, record.Count);
        Assert.Equal(new CedarString("stuff"), record[new CedarString("extra")]);
        CedarRecord entity = Assert.IsType<CedarRecord>(record[new CedarString("__entity")]);
        Assert.Equal(2, entity.Count);
        Assert.Equal(new CedarString("User"), entity[new CedarString("type")]);
        Assert.Equal(new CedarString("alice"), entity[new CedarString("id")]);
    }

    [Fact]
    public void Deserialize_ExtensionSentinelWithExtraMembers_IsRecord()
    {
        ICedarData value = CedarJson.DeserializeData(
            "{\"__extn\":{\"fn\":\"ip\",\"arg\":\"1.2.3.4\"},\"y\":true}");

        CedarRecord record = Assert.IsType<CedarRecord>(value);
        Assert.Equal(2, record.Count);
        Assert.True(record.TryGetValue(new CedarString("__extn"), out _));
        Assert.Equal(CedarBool.True, record[new CedarString("y")]);
    }

    [Fact]
    public void Deserialize_ExtensionSentinelWithImplicitExtensionMembers_IsRecord()
    {
        ICedarData value = CedarJson.DeserializeData(
            "{\"__extn\":{\"fn\":\"ip\",\"arg\":\"1.2.3.4\"},\"fn\":\"ip\",\"arg\":\"1.2.3.4\"}");

        CedarRecord record = Assert.IsType<CedarRecord>(value);
        Assert.Equal(3, record.Count);
        Assert.True(record.TryGetValue(new CedarString("__extn"), out _));
        Assert.Equal(new CedarString("ip"), record[new CedarString("fn")]);
        Assert.Equal(new CedarString("1.2.3.4"), record[new CedarString("arg")]);
    }

    [Theory]
    [InlineData("{\"__extn\":{\"fn\":1,\"arg\":\"1.2.3.4\"}}", "__extn")]
    [InlineData("{\"__entity\":1}", "__entity")]
    [InlineData("{\"__entity\":{\"id\":\"alice\"}}", "__entity")]
    [InlineData("{\"__entity\":{\"type\":\"User\"}}", "__entity")]
    [InlineData("{\"__entity\":{\"type\":1,\"id\":\"alice\"}}", "__entity")]
    [InlineData("{\"__entity\":{\"type\":\"User\",\"id\":1}}", "__entity")]
    [InlineData("{\"__extn\":1}", "__extn")]
    [InlineData("{\"__extn\":{\"arg\":\"1.2.3.4\"}}", "__extn")]
    [InlineData("{\"__extn\":{\"fn\":\"ip\"}}", "__extn")]
    [InlineData("{\"__EXTN\":{\"fn\":\"ip\",\"arg\":\"1.2.3.4\"}}", "__EXTN")]
    [InlineData("{\"__ENTITY\":{\"type\":\"User\",\"id\":\"a\"}}", "__ENTITY")]
    public void Deserialize_SingleMemberNonEscape_IsRecord(string json, string key)
    {
        CedarRecord record = Assert.IsType<CedarRecord>(CedarJson.DeserializeData(json));

        Assert.Equal(1, record.Count);
        Assert.True(record.TryGetValue(new CedarString(key), out _));
    }

    [Theory]
    [InlineData("{\"__extn\":{\"fn\":1,\"arg\":\"1.2.3.4\"}}")]
    [InlineData("{\"__entity\":1}")]
    [InlineData("{\"__entity\":{\"id\":\"alice\"}}")]
    [InlineData("{\"__entity\":{\"type\":\"User\"}}")]
    [InlineData("{\"__entity\":{\"type\":1,\"id\":\"alice\"}}")]
    [InlineData("{\"__entity\":{\"type\":\"User\",\"id\":1}}")]
    [InlineData("{\"__extn\":1}")]
    [InlineData("{\"__extn\":{\"arg\":\"1.2.3.4\"}}")]
    [InlineData("{\"__extn\":{\"fn\":\"ip\"}}")]
    [InlineData("{\"__entity\":{\"type\":\"User\",\"id\":\"alice\"},\"extra\":\"stuff\"}")]
    public void DeserializedRecordWithReservedKey_SerializeThrows(string json)
    {
        CedarRecord record = Assert.IsType<CedarRecord>(CedarJson.DeserializeData(json));

        Assert.ThrowsAny<JsonException>(() => CedarJson.SerializeData(record));
    }

    [Fact]
    public void Deserialize_EntityEscapeWithExtraPayloadMember_IsEntityUid()
    {
        ICedarData value = CedarJson.DeserializeData(
            "{\"__entity\":{\"type\":\"User\",\"id\":\"alice\",\"x\":1}}");

        Assert.Equal(
            new EntityUid(new EntityType("User"), new CedarString("alice")),
            Assert.IsType<EntityUid>(value));
    }

    [Fact]
    public void Deserialize_SetDeduplicatesMembers()
    {
        ICedarData value = CedarJson.DeserializeData(
            "[1,\"a\",{\"__entity\":{\"type\":\"User\",\"id\":\"alice\"}},1]");

        CedarSet expected = new(
            new CedarLong(1),
            new CedarString("a"),
            new EntityUid(new EntityType("User"), new CedarString("alice")));
        Assert.Equal(expected, Assert.IsType<CedarSet>(value));
    }

    [Fact]
    public void Deserialize_SetAllowsSurroundingWhitespace()
    {
        Assert.Equal(
            new CedarSet(new CedarLong(42)),
            Assert.IsType<CedarSet>(CedarJson.DeserializeData(" [42] ")));
    }

    [Theory]
    [InlineData("{\"__extn\":{\"fn\":\"ip\",\"arg\":1}}")]
    [InlineData("{\"__extn\":{\"fn\":\"ip\",\"arg\":{\"__extn\":{\"fn\":\"ip\",\"arg\":\"1.2.3.4\"}}}}")]
    [InlineData("{\"__extn\":{\"fn\":\"asdf\",\"arg\":1}}")]
    [InlineData("{\"__extn\":{\"fn\":\"ip\",\"arg\":null}}")]
    [InlineData("{\"__extn\":{\"fn\":\"ip\",\"arg\":\"1.2.3.4\",\"x\":null}}")]
    [InlineData("[1,null]")]
    [InlineData("{\"a\":null}")]
    [InlineData("{\"a\":\"b\",\"a\":\"c\"}")]
    [InlineData("{\"a\":{\"b\":1,\"b\":2}}")]
    [InlineData("{\"__entity\":{\"type\":\"User\",\"type\":\"X\",\"id\":\"a\"}}")]
    [InlineData("-0")]
    [InlineData("1.5")]
    [InlineData("[42] 43")]
    public void Deserialize_InvalidValue_ThrowsJsonException(string json)
    {
        Assert.Throws<JsonException>(() => CedarJson.DeserializeData(json));
    }

    [Fact]
    public void Deserialize_Boolean_ReturnsCedarBool()
    {
        ICedarData value = CedarJson.DeserializeData("false");

        CedarBool result = Assert.IsType<CedarBool>(value);
        Assert.False(result.Value);
    }

    [Fact]
    public void Deserialize_Long_ReturnsCedarLong()
    {
        ICedarData value = CedarJson.DeserializeData("42");

        CedarLong result = Assert.IsType<CedarLong>(value);
        Assert.Equal(42, result.Value);
    }

    [Fact]
    public void Deserialize_String_ReturnsCedarString()
    {
        ICedarData value = CedarJson.DeserializeData("\"hello\"");

        CedarString result = Assert.IsType<CedarString>(value);
        Assert.Equal("hello", result.Value);
    }

    [Fact]
    public void Deserialize_Set_ReturnsCedarSet()
    {
        ICedarData value = CedarJson.DeserializeData("[42]");

        CedarSet set = Assert.IsType<CedarSet>(value);
        Assert.Equal(1, set.Count);
        Assert.True(set.Contains(new CedarLong(42)));
    }

    [Fact]
    public void Deserialize_Record_ReturnsCedarRecord()
    {
        ICedarData value = CedarJson.DeserializeData("{\"a\":\"b\"}");

        CedarRecord record = Assert.IsType<CedarRecord>(value);
        Assert.True(record.TryGetValue(new CedarString("a"), out ICedarData actual));
        Assert.Equal(new CedarString("b"), Assert.IsType<CedarString>(actual));
    }

    [Fact]
    public void Deserialize_ExplicitIP_ReturnsCedarIpAddress()
    {
        ICedarData value = CedarJson.DeserializeData("{\"__extn\":{\"fn\":\"ip\",\"arg\":\"222.222.222.7\"}}");

        Assert.Equal(CedarIpAddress.Parse("222.222.222.7"), Assert.IsType<CedarIpAddress>(value));
    }

    [Fact]
    public void Deserialize_ExplicitSubnet_ReturnsCedarIpAddress()
    {
        ICedarData value = CedarJson.DeserializeData("{\"__extn\":{\"fn\":\"ip\",\"arg\":\"192.168.0.0/16\"}}");

        Assert.Equal(CedarIpAddress.Parse("192.168.0.0/16"), Assert.IsType<CedarIpAddress>(value));
    }

    [Fact]
    public void Deserialize_ExplicitDatetime_ReturnsCedarDatetime()
    {
        ICedarData value = CedarJson.DeserializeData("{\"__extn\":{\"fn\":\"datetime\",\"arg\":\"1970-01-01T00:00:01Z\"}}");

        Assert.Equal(CedarDatetime.Parse("1970-01-01T00:00:01Z"), Assert.IsType<CedarDatetime>(value));
    }

    [Fact]
    public void Deserialize_ExplicitDuration_ReturnsCedarDuration()
    {
        ICedarData value = CedarJson.DeserializeData("{\"__extn\":{\"fn\":\"duration\",\"arg\":\"1d12h30m30s500ms\"}}");

        Assert.Equal(CedarDuration.Parse("1d12h30m30s500ms"), Assert.IsType<CedarDuration>(value));
    }

    [Fact]
    public void RoundTrip_EntityUid_MarshalAndUnmarshal()
    {
        EntityUid uid = new(new EntityType("User"), new CedarString("alice"));

        string json = CedarJson.SerializeData(uid);
        ICedarData roundTripped = CedarJson.DeserializeData(json);

        Assert.Equal("{\"__entity\":{\"type\":\"User\",\"id\":\"alice\"}}", json);
        Assert.Equal(uid, Assert.IsType<EntityUid>(roundTripped));
    }

    [Fact]
    public void RoundTrip_RecordWithExtension_MarshalAndUnmarshal()
    {
        CedarRecord original = new(new RecordMap
        {
            [new CedarString("ip")] = CedarIpAddress.Parse("222.222.222.7")
        });

        string json = CedarJson.SerializeData(original);
        ICedarData roundTripped = CedarJson.DeserializeData(json);

        Assert.Equal("{\"ip\":{\"__extn\":{\"fn\":\"ip\",\"arg\":\"222.222.222.7\"}}}", json);
        CedarAssert.Equal(original, Assert.IsType<CedarRecord>(roundTripped));
    }

    [Fact]
    public void Serialize_RecordKeysAreSortedAlphabetically()
    {
        CedarRecord record = new(new RecordMap
        {
            [new CedarString("ak")] = new CedarString("av"),
            [new CedarString("ck")] = new CedarString("cv"),
            [new CedarString("bk")] = new CedarString("bv")
        });

        string json = CedarJson.SerializeData(record);

        Assert.Equal("{\"ak\":\"av\",\"bk\":\"bv\",\"ck\":\"cv\"}", json);
    }

    [Theory]
    [InlineData("entity")]
    [InlineData("extension")]
    [InlineData("with-other-key")]
    [InlineData("nested-record")]
    [InlineData("set")]
    [InlineData("entity-attributes")]
    [InlineData("entity-tags")]
    [InlineData("entity-map")]
    public void Serialize_RecordWithReservedKeyInContainer_Throws(string container)
    {
        CedarRecord entityPayload = new(new RecordMap
        {
            [new CedarString("type")] = new CedarString("User"),
            [new CedarString("id")] = new CedarString("bob")
        });
        CedarRecord entityEscape = new(new RecordMap
        {
            [new CedarString("__entity")] = entityPayload
        });
        EntityUid uid = new(new EntityType("User"), new CedarString("alice"));
        Entity entity = new(uid, new EntityUidSet(), entityEscape, new CedarRecord());

        Action serialize = container switch
        {
            "entity" => () => CedarJson.SerializeData(entityEscape),
            "extension" => () => CedarJson.SerializeData(new CedarRecord(new RecordMap
            {
                [new CedarString("__extn")] = new CedarRecord(new RecordMap
                {
                    [new CedarString("fn")] = new CedarString("ip"),
                    [new CedarString("arg")] = new CedarString("127.0.0.1")
                })
            })),
            "with-other-key" => () => CedarJson.SerializeData(new CedarRecord(new RecordMap
            {
                [new CedarString("tier")] = new CedarString("guest"),
                [new CedarString("__entity")] = entityPayload
            })),
            "nested-record" => () => CedarJson.SerializeData(new CedarRecord(new RecordMap
            {
                [new CedarString("session")] = entityEscape
            })),
            "set" => () => CedarJson.SerializeData(new CedarSet(entityEscape)),
            "entity-attributes" => () => CedarJson.SerializeEntity(entity),
            "entity-tags" => () => CedarJson.SerializeEntity(entity with
            {
                Attributes = new CedarRecord(),
                Tags = entityEscape
            }),
            "entity-map" => () => CedarJson.SerializeEntityMap(new EntityMap([entity])),
            _ => throw new ArgumentOutOfRangeException(nameof(container), container, null)
        };

        Assert.ThrowsAny<JsonException>(serialize);
    }

    [Fact]
    public void Serialize_RecordWithSimilarReservedKeys_Succeeds()
    {
        CedarRecord record = new(new RecordMap
        {
            [new CedarString("__ENTITY")] = new CedarLong(1),
            [new CedarString("__entity ")] = new CedarLong(2),
            [new CedarString("_entity")] = new CedarLong(3),
            [new CedarString("entity")] = new CedarLong(4)
        });

        Assert.Equal(
            "{\"__ENTITY\":1,\"__entity \":2,\"_entity\":3,\"entity\":4}",
            CedarJson.SerializeData(record));
    }

    [Fact]
    public void Serialize_RecordKeysAreSortedByUtf8Bytes()
    {
        CedarRecord record = new(new RecordMap
        {
            [new CedarString("b")] = new CedarLong(1),
            [new CedarString("a")] = new CedarLong(2),
            [new CedarString("B")] = new CedarLong(3),
            [new CedarString("A")] = new CedarLong(4),
            [new CedarString("aa")] = new CedarLong(5),
            [new CedarString("a\u0000")] = new CedarLong(6),
            [new CedarString("")] = new CedarLong(7),
            [new CedarString("_")] = new CedarLong(8),
            [new CedarString("\t")] = new CedarLong(9),
            [new CedarString("\u001f")] = new CedarLong(10),
            [new CedarString("\"")] = new CedarLong(11),
            [new CedarString("\\")] = new CedarLong(12),
            [new CedarString("~")] = new CedarLong(13),
            [new CedarString("\u007f")] = new CedarLong(14),
            [new CedarString("e\u0301")] = new CedarLong(15),
            [new CedarString("\u00e9")] = new CedarLong(16),
            [new CedarString("\u00ff")] = new CedarLong(17),
            [new CedarString("\u0100")] = new CedarLong(18),
            [new CedarString("\u2028")] = new CedarLong(19),
            [new CedarString("\u4e2d")] = new CedarLong(20),
            [new CedarString("\ue000")] = new CedarLong(21),
            [new CedarString("\ufffd")] = new CedarLong(22),
            [new CedarString("\U0001F600")] = new CedarLong(23),
            [new CedarString("\U0010FFFF")] = new CedarLong(24)
        });
        string[] expectedKeys =
        [
            "", "\t", "\u001f", "\"", "A", "B", "\\", "_", "a", "a\u0000", "aa", "b",
            "e\u0301", "~", "\u007f", "\u00e9", "\u00ff", "\u0100", "\u2028", "\u4e2d",
            "\ue000", "\ufffd", "\U0001F600", "\U0010FFFF"
        ];
        long[] expectedValues =
        [
            7, 9, 10, 11, 4, 3, 12, 8, 2, 6, 5, 1,
            15, 13, 14, 16, 17, 18, 19, 20, 21, 22, 23, 24
        ];

        string json = CedarJson.SerializeData(record);
        using JsonDocument document = JsonDocument.Parse(json);
        JsonProperty[] properties = document.RootElement.EnumerateObject().ToArray();

        Assert.Equal(expectedKeys, record.Keys.Select(static key => key.Value));
        Assert.Equal(expectedKeys.Length, properties.Length);
        for (int index = 0; index < properties.Length; index++)
        {
            Assert.Equal(expectedKeys[index], properties[index].Name);
            Assert.Equal(expectedValues[index], properties[index].Value.GetInt64());
        }
    }

    [Fact]
    public void Serialize_NestedRecordKeysAreSorted()
    {
        CedarRecord record = new(new RecordMap
        {
            [new CedarString("y")] = new CedarRecord(new RecordMap
            {
                [new CedarString("a")] = new CedarLong(0),
                [new CedarString("d")] = new CedarLong(3),
                [new CedarString("b")] = new CedarLong(1),
                [new CedarString("c")] = new CedarLong(2)
            }),
            [new CedarString("x")] = new CedarSet(new CedarRecord(new RecordMap
            {
                [new CedarString("f")] = new CedarLong(5),
                [new CedarString("e")] = new CedarLong(4),
                [new CedarString("z")] = new CedarLong(6)
            }))
        });

        Assert.Equal("{\"x\":[{\"e\":4,\"f\":5,\"z\":6}],\"y\":{\"a\":0,\"b\":1,\"c\":2,\"d\":3}}", CedarJson.SerializeData(record));
    }

    [Fact]
    public void Serialize_RecordWithIllFormedKey_Throws()
    {
        CedarRecord record = new(new RecordMap
        {
            [new CedarString("\uDE01")] = CedarBool.False
        });

        Assert.ThrowsAny<JsonException>(() => CedarJson.SerializeData(record));
    }

    [Fact]
    public void Serialize_IllFormedStringValueInRecord_Throws()
    {
        CedarRecord record = new(new RecordMap
        {
            [new CedarString("value")] = new CedarString("\uD800")
        });

        Assert.ThrowsAny<JsonException>(() => CedarJson.SerializeData(record));
    }

    [Fact]
    public void Serialize_IllFormedStringValueInSet_Throws()
    {
        CedarSet set = new(new CedarString("\uD800"));

        Assert.ThrowsAny<JsonException>(() => CedarJson.SerializeData(set));
    }

    [Fact]
    public void Serialize_SurrogatePairKeyAndValue_RoundTrip()
    {
        CedarRecord record = new(new RecordMap
        {
            [new CedarString("\U0001F600")] = new CedarString("\U0010FFFF")
        });

        ICedarData roundTripped = CedarJson.DeserializeData(CedarJson.SerializeData(record));

        CedarAssert.Equal(record, Assert.IsType<CedarRecord>(roundTripped));
    }

    [Fact]
    public void Deserialize_RecordDuplicateKey_Throws()
    {
        Assert.ThrowsAny<JsonException>(() => CedarJson.DeserializeData("{\"a\":1,\"a\":2}"));
    }

    [Fact]
    public void Deserialize_RecordInvalidUtf8Key_Throws()
    {
        byte[] json = Encoding.UTF8.GetBytes("{\"?\":1}");
        json[Array.IndexOf(json, (byte)'?')] = 0xFF;

        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<ICedarData>(json, CedarJson.CreateOptions()));
    }
}
