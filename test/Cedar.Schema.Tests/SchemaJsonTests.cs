using System;
using System.Collections.Generic;
using System.Text.Json;
using Cedar.Schema.Internal;
using Cedar.Types;
using Xunit;

namespace Cedar.Schema.Tests;

public sealed class SchemaJsonTests
{
    [Fact]
    public void MarshalJson_WritesEmptySchemaAsEmptyObject()
    {
        Assert.Equal("{}", new SchemaDocument().MarshalJson());
    }

    [Fact]
    public void MarshalJson_MatchesExpectedSamplePayload()
    {
        SchemaDocument document = SchemaDocument.UnmarshalCedar(SchemaTestData.SampleCedar);

        SchemaAssert.JsonEqual(SchemaTestData.SampleJson, document.MarshalJson());
    }

    [Fact]
    public void UnmarshalJson_ReadsSamplePayload()
    {
        SchemaDocument document = SchemaDocument.UnmarshalJson(SchemaTestData.SampleJson);

        Assert.Contains(new Ident("Address"), document.GlobalNamespace.CommonTypes.Keys);
        Assert.Contains(new Ident("User"), document.GlobalNamespace.Entities.Keys);
        Assert.Contains("view", document.GlobalNamespace.Actions.Keys);
        Assert.Contains("MyApp", document.Namespaces.Keys);
    }

    [Fact]
    public void UnmarshalJson_ConvertsBuiltinsAndExtensionTypesToCanonicalCedar()
    {
        const string json =
            """
            {
              "": {
                "entityTypes": {
                  "User": {
                    "shape": {
                      "type": "Record",
                      "attributes": {
                        "flag": { "type": "Boolean" },
                        "stamp": { "type": "Extension", "name": "datetime" }
                      }
                    }
                  }
                },
                "actions": {}
              }
            }
            """;

        string cedar = SchemaDocument.UnmarshalJson(json).MarshalCedar();

        Assert.Contains("flag: Bool", cedar, StringComparison.Ordinal);
        Assert.Contains("stamp: datetime", cedar, StringComparison.Ordinal);
    }

    [Fact]
    public void MarshalJson_RoundTripsEnumEntities()
    {
        SchemaDocument document = SchemaDocument.UnmarshalCedar("""entity Role enum ["admin", "user"];""");

        SchemaAssert.JsonEqual(
            """
            {
              "": {
                "entityTypes": {
                  "Role": {
                    "enum": [
                      "admin",
                      "user"
                    ]
                  }
                },
                "actions": {}
              }
            }
            """,
            document.MarshalJson());
    }

    [Fact]
    public void UnmarshalJson_EnumWithAnnotations_Accepted()
    {
        const string json = """{"":{"entityTypes":{"A":{"enum":["x",""],"annotations":{"k":"v"}}},"actions":{}}}""";

        SchemaDocument document = SchemaDocument.UnmarshalJson(json);
        EnumDecl enumDeclaration = document.GlobalNamespace.Enums[new Ident("A")];

        Assert.Equal(["x", ""], enumDeclaration.Values);
        Assert.Equal([new SchemaAnnotation(new Ident("k"), "v")], enumDeclaration.Annotations);
        Assert.DoesNotContain(new Ident("A"), document.GlobalNamespace.Entities.Keys);
    }

    [Theory]
    [InlineData("{\"enum\":[]}")]
    [InlineData("{\"enum\":null}")]
    [InlineData("{\"enum\":[null]}")]
    [InlineData("{\"enum\":[\"x\",null]}")]
    [InlineData("{\"enum\":[1]}")]
    [InlineData("{\"enum\":[\"x\"],\"memberOfTypes\":[]}")]
    [InlineData("{\"enum\":[\"x\"],\"shape\":{\"type\":\"Record\",\"attributes\":{}}}")]
    [InlineData("{\"enum\":[\"x\"],\"tags\":{\"type\":\"String\"}}")]
    public void UnmarshalJson_InvalidEnum_Throws(string entityType)
    {
        string json = "{\"\":{\"entityTypes\":{\"A\":" + entityType + "},\"actions\":{}}}";

        Assert.Throws<JsonException>(() => SchemaDocument.UnmarshalJson(json));
    }

    [Fact]
    public void MarshalJson_SerializesEntityTagsAsTags()
    {
        SchemaDocument document = SchemaDocument.UnmarshalCedar("""entity Photo tags String;""");

        string json = document.MarshalJson();

        Assert.Contains("\"tags\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("additionalAttributes", json, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_ReadsTagsAsTags()
    {
        const string json =
            """
            {
              "": {
                "entityTypes": {
                  "Photo": {
                    "tags": { "type": "String" }
                  }
                },
                "actions": {}
              }
            }
            """;

        SchemaDocument document = SchemaDocument.UnmarshalJson(json);
        EntityDecl entity = Assert.Single(document.GlobalNamespace.Entities).Value;

        Assert.NotNull(entity.Tags);
    }

    [Fact]
    public void HumanToJsonConverter_ConvertsBothDirections()
    {
        string json = HumanToJsonConverter.ConvertCedarToJson(SchemaTestData.SampleCedar);
        string cedar = HumanToJsonConverter.ConvertJsonToCedar(json);

        SchemaAssert.JsonEqual(SchemaTestData.SampleJson, json);
        Assert.Equal(SchemaDocument.UnmarshalCedar(SchemaTestData.SampleCedar).MarshalCedar(), cedar);
    }

    [Fact]
    public void UnmarshalJson_AcceptsShorthandCommonTypeRef()
    {
        const string json =
            """
            {
              "": {
                "entityTypes": {},
                "actions": {},
                "commonTypes": {
                  "Broken": {
                    "type": "Nope"
                  }
                }
              }
            }
            """;

        SchemaDocument document = SchemaDocument.UnmarshalJson(json);

        Assert.Equal(new TypeRef("Nope"), document.GlobalNamespace.CommonTypes[new Ident("Broken")].Type);
    }

    [Fact]
    public void FromJsonType_AcceptsShorthandInCommonTypeAlias()
    {
        const string json =
            """
            {
              "": {
                "entityTypes": {},
                "actions": {},
                "commonTypes": {
                  "Alias": {
                    "type": "PersonType"
                  }
                }
              }
            }
            """;

        SchemaDocument document = SchemaDocument.UnmarshalJson(json);

        Assert.Equal(new TypeRef("PersonType"), document.GlobalNamespace.CommonTypes[new Ident("Alias")].Type);
    }

    [Fact]
    public void FromJsonType_AcceptsShorthandInEntityTags()
    {
        const string json =
            """
            {
              "": {
                "entityTypes": {
                  "Foo": {
                    "tags": {
                      "type": "Unknown"
                    }
                  }
                },
                "actions": {}
              }
            }
            """;

        SchemaDocument document = SchemaDocument.UnmarshalJson(json);

        Assert.Equal(new TypeRef("Unknown"), Assert.IsType<TypeRef>(document.GlobalNamespace.Entities[new Ident("Foo")].Tags));
    }

    [Fact]
    public void FromJsonType_AcceptsShorthandInEntityShapeAttribute()
    {
        const string json =
            """
            {
              "": {
                "entityTypes": {
                  "Foo": {
                    "shape": {
                      "type": "Record",
                      "attributes": {
                        "bar": {
                          "type": "PersonType"
                        }
                      }
                    }
                  }
                },
                "actions": {}
              }
            }
            """;

        SchemaDocument document = SchemaDocument.UnmarshalJson(json);
        RecordType shape = Assert.IsType<RecordType>(document.GlobalNamespace.Entities[new Ident("Foo")].Shape);

        Assert.Equal(new TypeRef("PersonType"), Assert.IsType<TypeRef>(shape.Attributes["bar"].Type));
    }

    [Fact]
    public void FromJsonType_AcceptsShorthandInActionContext()
    {
        const string json =
            """
            {
              "": {
                "entityTypes": {},
                "actions": {
                  "view": {
                    "appliesTo": {
                      "principalTypes": [],
                      "resourceTypes": [],
                      "context": {
                        "type": "ContextType"
                      }
                    }
                  }
                }
              }
            }
            """;

        SchemaDocument document = SchemaDocument.UnmarshalJson(json);
        ActionDecl action = document.GlobalNamespace.Actions["view"];

        Assert.NotNull(action.AppliesTo);
        Assert.Null(action.AppliesTo!.ContextRecord);
        Assert.Equal(new TypeRef("ContextType"), Assert.IsType<TypeRef>(action.AppliesTo.ContextPath));
    }

    [Fact]
    public void FromJsonType_AcceptsShorthandInSetElement()
    {
        const string json =
            """
            {
              "": {
                "entityTypes": {},
                "actions": {},
                "commonTypes": {
                  "Alias": {
                    "type": "Set",
                    "element": {
                      "type": "PersonType"
                    }
                  }
                }
              }
            }
            """;

        SchemaDocument document = SchemaDocument.UnmarshalJson(json);
        SetType alias = Assert.IsType<SetType>(document.GlobalNamespace.CommonTypes[new Ident("Alias")].Type);

        Assert.Equal(new TypeRef("PersonType"), Assert.IsType<TypeRef>(alias.Element));
    }

    [Fact]
    public void FromJsonType_StillRejectsSetMissingElement()
    {
        const string json =
            """
            {
              "": {
                "entityTypes": {
                  "Foo": {
                    "tags": {
                      "type": "Set"
                    }
                  }
                },
                "actions": {}
              }
            }
            """;

        Assert.Throws<JsonException>(() => SchemaDocument.UnmarshalJson(json));
    }

    [Fact]
    public void UnmarshalJson_PreservesOptionalAttributesAndAnnotations()
    {
        SchemaDocument document = SchemaDocument.UnmarshalJson(SchemaTestData.SampleJson);
        RecordType address = Assert.IsType<RecordType>(document.GlobalNamespace.CommonTypes[new Ident("Address")].Type);

        Assert.True(address.Attributes["zipcode"].Optional);
        Assert.Equal("town", address.Attributes["city"].Annotations[0].Value);
    }

    [Fact]
    public void MarshalJson_SerializesNamedContextTypeAsEntityOrCommon()
    {
        const string cedar =
            """
            type CommonCtx = {
                ok: Bool,
            };

            action go appliesTo {
                principal: User,
                resource: Doc,
                context: CommonCtx,
            };
            """;

        string json = SchemaDocument.UnmarshalCedar(cedar).MarshalJson();

        Assert.Contains("\"context\"", json, StringComparison.Ordinal);
        Assert.Contains("\"EntityOrCommon\"", json, StringComparison.Ordinal);
        Assert.Contains("\"CommonCtx\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmarshalJson_DeserializesNamedContextTypeAsContextPath()
    {
        const string json =
            """
            {
              "": {
                "entityTypes": {},
                "actions": {
                  "go": {
                    "appliesTo": {
                      "principalTypes": ["User"],
                      "resourceTypes": ["Doc"],
                      "context": {
                        "type": "EntityOrCommon",
                        "name": "CommonCtx"
                      }
                    }
                  }
                }
              }
            }
            """;

        SchemaDocument document = SchemaDocument.UnmarshalJson(json);
        ActionDecl action = Assert.Single(document.GlobalNamespace.Actions).Value;

        Assert.NotNull(action.AppliesTo);
        Assert.Null(action.AppliesTo!.ContextRecord);
        Assert.NotNull(action.AppliesTo.ContextPath);
        Assert.Equal("CommonCtx", action.AppliesTo.ContextPath!.Name);
    }

    // --- Ported from Go json_test.go: TestParsesExampleSchema round-trip ---

    [Fact]
    public void UnmarshalJson_MarshalJson_RoundTripsEntityWithMultipleAttributes()
    {
        const string json =
            """
            {
              "": {
                "entityTypes": {
                  "User": {
                    "shape": {
                      "type": "Record",
                      "attributes": {
                        "name": { "type": "EntityOrCommon", "name": "String" },
                        "age": { "type": "EntityOrCommon", "name": "Long" },
                        "active": { "type": "EntityOrCommon", "name": "Bool" }
                      }
                    }
                  }
                },
                "actions": {}
              }
            }
            """;

        SchemaDocument first = SchemaDocument.UnmarshalJson(json);
        string serialized = first.MarshalJson();
        SchemaDocument second = SchemaDocument.UnmarshalJson(serialized);

        Assert.Equal(first.MarshalJson(), second.MarshalJson());
    }

    // --- Ported from Go schema_test.go (x/exp): TestSchemaJSONMarshalUnmarshal with empty ---

    [Fact]
    public void UnmarshalJson_EmptyObject_RoundTrips()
    {
        SchemaDocument document = SchemaDocument.UnmarshalJson("{}");

        Assert.Equal("{}", document.MarshalJson());
    }

    // --- Ported from Go convert_json_test.go: TestConvertJsonToHumanRoundtrip ---

    [Fact]
    public void UnmarshalJson_ToHumanAndBack_PreservesJsonSemantics()
    {
        string json = SchemaTestData.SampleJson;
        SchemaDocument fromJson = SchemaDocument.UnmarshalJson(json);
        string cedar = fromJson.MarshalCedar();
        SchemaDocument fromCedar = SchemaDocument.UnmarshalCedar(cedar);
        string roundTripJson = fromCedar.MarshalJson();

        SchemaAssert.JsonEqual(json, roundTripJson);
    }

    // --- Ported from Go json_test.go: entity parent serialization ---

    [Fact]
    public void MarshalJson_SerializesEntityMemberOfRelationship()
    {
        SchemaDocument document = SchemaDocument.UnmarshalCedar(
            """
            entity Group;
            entity User in [Group] {
                name: String,
            };
            """);

        string json = document.MarshalJson();

        Assert.Contains("memberOfTypes", json, StringComparison.Ordinal);
        Assert.Contains("Group", json, StringComparison.Ordinal);
    }

    // --- Ported from Go json_test.go: Set type serialization ---

    [Fact]
    public void MarshalJson_SerializesSetTypeInEntityShape()
    {
        SchemaDocument document = SchemaDocument.UnmarshalCedar(
            """
            entity User {
                tags: Set<String>,
            };
            """);

        string json = document.MarshalJson();

        Assert.Contains("\"Set\"", json, StringComparison.Ordinal);
        Assert.Contains("element", json, StringComparison.Ordinal);
    }

    // --- Ported from Go schema_test.go: JSON schema with action parents ---

    [Fact]
    public void UnmarshalJson_ActionMemberOfRoundTrips()
    {
        const string json =
            """
            {
              "": {
                "entityTypes": {},
                "actions": {
                  "read": {},
                  "view": {
                    "memberOf": [
                      { "id": "read" }
                    ]
                  }
                }
              }
            }
            """;

        SchemaDocument document = SchemaDocument.UnmarshalJson(json);
        string roundTrip = document.MarshalJson();

        SchemaAssert.JsonEqual(json, roundTrip);
    }

    [Theory]
    [InlineData("{\"\":{\"actions\":{}}}")]
    [InlineData("{\"\":{\"entityTypes\":null,\"actions\":{}}}")]
    [InlineData("{\"\":{\"entityTypes\":{}}}")]
    [InlineData("{\"\":{\"entityTypes\":{},\"actions\":null}}")]
    [InlineData("{\"NS\":{\"entityTypes\":{}}}")]
    [InlineData("{\"NS\":{\"actions\":{}}}")]
    [InlineData("{\"NS\":null}")]
    public void UnmarshalJson_NamespaceMissingRequiredMembers_Throws(string json)
    {
        Assert.Throws<JsonException>(() => SchemaDocument.UnmarshalJson(json));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"type\":null}")]
    [InlineData("{\"type\":\"\"}")]
    [InlineData("{\"type\":\"Entity\"}")]
    [InlineData("{\"type\":\"Extension\"}")]
    [InlineData("{\"type\":\"EntityOrCommon\"}")]
    [InlineData("{\"type\":\"Entity\",\"name\":\"\"}")]
    [InlineData("{\"type\":\"Extension\",\"name\":null}")]
    [InlineData("{\"type\":\"Record\",\"attributes\":{\"a\":{}}}")]
    [InlineData("{\"type\":\"Set\",\"element\":{}}")]
    public void UnmarshalJson_TypeMissingRequiredMembers_Throws(string type)
    {
        string json = "{\"\":{\"entityTypes\":{},\"actions\":{},\"commonTypes\":{\"T\":" + type + "}}}";

        Assert.Throws<JsonException>(() => SchemaDocument.UnmarshalJson(json));
    }

    [Fact]
    public void UnmarshalJson_EntityShapeMissingType_Throws()
    {
        const string json = "{\"\":{\"entityTypes\":{\"A\":{\"shape\":{\"attributes\":{}}}},\"actions\":{}}}";

        Assert.Throws<JsonException>(() => SchemaDocument.UnmarshalJson(json));
    }

    [Theory]
    [InlineData("{\"type\":\"Set\",\"element\":{\"type\":\"Long\"}}")]
    [InlineData("{\"type\":\"Record\",\"attributes\":{}}")]
    [InlineData("{\"type\":\"Entity\",\"name\":\"User\"}")]
    [InlineData("{\"type\":\"Extension\",\"name\":\"ipaddr\"}")]
    [InlineData("{\"type\":\"EntityOrCommon\",\"name\":\"User\"}")]
    [InlineData("{\"type\":\"Long\"}")]
    [InlineData("{\"type\":\"PersonType\"}")]
    [InlineData("{\"type\":\"Long\",\"name\":null}")]
    [InlineData("{\"type\":\"Long\",\"element\":null,\"attributes\":null}")]
    public void UnmarshalJson_TypeMembersMatchingKind_Accepted(string type)
    {
        string json = "{\"\":{\"entityTypes\":{},\"actions\":{},\"commonTypes\":{\"PersonType\":{\"type\":\"Long\"},\"T\":" + type + "}}}";

        Assert.NotNull(SchemaDocument.UnmarshalJson(json));
    }

    [Theory]
    [InlineData("{\"type\":\"Long\",\"name\":\"x\"}")]
    [InlineData("{\"type\":\"String\",\"element\":{\"type\":\"Long\"}}")]
    [InlineData("{\"type\":\"Boolean\",\"attributes\":{}}")]
    [InlineData("{\"type\":\"PersonType\",\"name\":\"x\"}")]
    [InlineData("{\"type\":\"Set\",\"element\":{\"type\":\"Long\"},\"name\":\"x\"}")]
    [InlineData("{\"type\":\"Set\",\"element\":{\"type\":\"Long\"},\"attributes\":{}}")]
    [InlineData("{\"type\":\"Record\",\"attributes\":{},\"element\":{\"type\":\"Long\"}}")]
    [InlineData("{\"type\":\"Record\",\"attributes\":{},\"name\":\"x\"}")]
    [InlineData("{\"type\":\"Entity\",\"name\":\"User\",\"element\":{\"type\":\"Long\"}}")]
    [InlineData("{\"type\":\"Extension\",\"name\":\"ipaddr\",\"attributes\":{}}")]
    [InlineData("{\"type\":\"Record\",\"attributes\":{\"a\":{\"type\":\"Long\",\"name\":\"x\"}}}")]
    [InlineData("{\"type\":\"Set\",\"element\":{\"type\":\"Long\",\"name\":\"x\"}}")]
    public void UnmarshalJson_TypeMemberWrongKind_Throws(string type)
    {
        string json = "{\"\":{\"entityTypes\":{},\"actions\":{},\"commonTypes\":{\"PersonType\":{\"type\":\"Long\"},\"T\":" + type + "}}}";

        Assert.Throws<JsonException>(() => SchemaDocument.UnmarshalJson(json));
    }

    [Fact]
    public void UnmarshalJson_EntityShapeWrongKindMember_Throws()
    {
        const string json = "{\"\":{\"entityTypes\":{\"Foo\":{\"shape\":{\"type\":\"Record\",\"attributes\":{},\"name\":\"x\"}}},\"actions\":{}}}";

        JsonException exception = Assert.Throws<JsonException>(() => SchemaDocument.UnmarshalJson(json));

        Assert.Equal("entity \"Foo\" shape: type \"Record\" cannot have \"name\"", exception.Message);
    }

    [Fact]
    public void UnmarshalJson_EntityShapeTypeReference_RoundTrips()
    {
        const string json = """{"NS":{"entityTypes":{"User":{"shape":{"type":"Profile"}}},"actions":{},"commonTypes":{"Profile":{"type":"Record","attributes":{"name":{"type":"String"}}}}}}""";

        SchemaDocument document = SchemaDocument.UnmarshalJson(json);
        EntityDecl user = document.Namespaces["NS"].Entities[new Ident("User")];

        Assert.Null(user.Shape);
        Assert.Equal(new TypeRef("Profile"), user.ShapeType);

        SchemaDocument roundTripped = SchemaDocument.UnmarshalJson(document.MarshalJson());
        EntityDecl roundTrippedUser = roundTripped.Namespaces["NS"].Entities[new Ident("User")];
        Assert.Null(roundTrippedUser.Shape);
        Assert.Equal(new TypeRef("Profile"), roundTrippedUser.ShapeType);
    }

    [Fact]
    public void UnmarshalJson_EntityShapeEntityOrCommon_SetsShapeType()
    {
        const string json = """{"":{"commonTypes":{"R":{"type":"Record","attributes":{}}},"entityTypes":{"A":{"shape":{"type":"EntityOrCommon","name":"R"}}},"actions":{}}}""";

        EntityDecl entity = SchemaDocument.UnmarshalJson(json).GlobalNamespace.Entities[new Ident("A")];

        Assert.Null(entity.Shape);
        Assert.Equal(new TypeRef("R"), entity.ShapeType);
    }

    [Fact]
    public void UnmarshalJson_EntityShapeString_SetsShapeType()
    {
        const string json = """{"":{"entityTypes":{"A":{"shape":{"type":"String"}}},"actions":{}}}""";

        EntityDecl entity = SchemaDocument.UnmarshalJson(json).GlobalNamespace.Entities[new Ident("A")];

        Assert.Null(entity.Shape);
        Assert.IsType<StringType>(entity.ShapeType);
    }

    [Fact]
    public void UnmarshalJson_EntityShapeInvalidAttribute_PrefixesError()
    {
        const string json = """{"":{"entityTypes":{"Foo":{"shape":{"type":"Record","attributes":{"a":{"type":"Long","name":"x"}}}}},"actions":{}}}""";

        JsonException exception = Assert.Throws<JsonException>(() => SchemaDocument.UnmarshalJson(json));

        Assert.Equal("entity \"Foo\" shape: type \"Long\" cannot have \"name\"", exception.Message);
        Assert.IsType<JsonException>(exception.InnerException);
    }

    [Fact]
    public void UnmarshalJson_EmptyNamespaceAnnotations_Throws()
    {
        const string json = """{"":{"entityTypes":{},"actions":{},"annotations":{"doc":"x"}}}""";

        JsonException exception = Assert.Throws<JsonException>(() => SchemaDocument.UnmarshalJson(json));

        Assert.Equal("annotations are not allowed on the empty namespace", exception.Message);
    }

    [Fact]
    public void UnmarshalJson_EmptyNamespaceEmptyAnnotations_Accepted()
    {
        const string json = """{"":{"entityTypes":{},"actions":{},"annotations":{}}}""";

        SchemaDocument document = SchemaDocument.UnmarshalJson(json);

        Assert.Empty(document.GlobalNamespace.Annotations);
    }

    [Fact]
    public void UnmarshalJson_NamedNamespaceAnnotations_Preserved()
    {
        const string json = """{"NS":{"entityTypes":{},"actions":{},"annotations":{"doc":"x"}}}""";

        SchemaDocument document = SchemaDocument.UnmarshalJson(json);

        Assert.Equal([new SchemaAnnotation(new Ident("doc"), "x")], document.Namespaces["NS"].Annotations);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"principalTypes\":null,\"resourceTypes\":null}")]
    public void UnmarshalJson_AppliesToMissingOrNullTypeLists_Accepted(string appliesTo)
    {
        string json = "{\"\":{\"entityTypes\":{},\"actions\":{\"view\":{\"appliesTo\":" + appliesTo + "}}}}";

        SchemaDocument document = SchemaDocument.UnmarshalJson(json);
        AppliesToDecl? result = document.GlobalNamespace.Actions["view"].AppliesTo;

        Assert.NotNull(result);
        Assert.Empty(result!.Principals);
        Assert.Empty(result.Resources);
    }

    [Fact]
    public void MarshalJson_EmptyAppliesTo_WritesEmptyLists()
    {
        const string json = "{\"\":{\"entityTypes\":{},\"actions\":{\"view\":{\"appliesTo\":{}}}}}";
        const string expected = "{\"\":{\"entityTypes\":{},\"actions\":{\"view\":{\"appliesTo\":{\"principalTypes\":[],\"resourceTypes\":[]}}}}}";

        string actual = SchemaDocument.UnmarshalJson(json).MarshalJson();

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void MarshalJson_Sorted()
    {
        SchemaDocument document = new()
        {
            GlobalNamespace = new NamespaceDecl
            {
                Entities = new Dictionary<Ident, EntityDecl>
                {
                    [new Ident("b")] = new()
                    {
                        Annotations =
                        [
                            new SchemaAnnotation(new Ident("z"), "1"),
                            new SchemaAnnotation(new Ident("y"), "2")
                        ],
                        Shape = new RecordType
                        {
                            Attributes = new Dictionary<string, AttributeDecl>(StringComparer.Ordinal)
                            {
                                ["q"] = new() { Type = new StringType() },
                                ["p"] = new() { Type = new LongType(), Optional = true }
                            }
                        }
                    },
                    [new Ident("a")] = new()
                },
                Actions = new Dictionary<string, ActionDecl>(StringComparer.Ordinal)
                {
                    ["view"] = new() { AppliesTo = new AppliesToDecl() },
                    ["edit"] = new()
                }
            },
            Namespaces = new Dictionary<string, NamespaceDecl>(StringComparer.Ordinal)
            {
                ["NS2"] = new(),
                ["NS1"] = new()
                {
                    CommonTypes = new Dictionary<Ident, CommonTypeDecl>
                    {
                        [new Ident("T2")] = new() { Type = new BoolType() },
                        [new Ident("T1")] = new() { Type = new StringType() }
                    }
                }
            }
        };

        const string expected = "{\"\":{\"entityTypes\":{\"a\":{},\"b\":{\"shape\":{\"type\":\"Record\",\"attributes\":{\"p\":{\"type\":\"Long\",\"required\":false},\"q\":{\"type\":\"String\"}}},\"annotations\":{\"y\":\"2\",\"z\":\"1\"}}},\"actions\":{\"edit\":{},\"view\":{\"appliesTo\":{\"principalTypes\":[],\"resourceTypes\":[]}}}},\"NS1\":{\"entityTypes\":{},\"actions\":{},\"commonTypes\":{\"T1\":{\"type\":\"String\"},\"T2\":{\"type\":\"Boolean\"}}},\"NS2\":{\"entityTypes\":{},\"actions\":{}}}";

        Assert.Equal(expected, document.MarshalJson());
    }

    [Fact]
    public void MarshalJson_NamespaceWritesRequiredEmptyCollections()
    {
        string actionJson = SchemaDocument.UnmarshalCedar("action view;").MarshalJson();
        string entityJson = SchemaDocument.UnmarshalCedar("namespace NS { entity A; }").MarshalJson();

        SchemaAssert.JsonEqual("{\"\":{\"entityTypes\":{},\"actions\":{\"view\":{}}}}", actionJson);
        SchemaAssert.JsonEqual("{\"NS\":{\"entityTypes\":{\"A\":{}},\"actions\":{}}}", entityJson);
    }

    [Theory]
    [InlineData("{\"\":{\"entityTypes\":{},\"actions\":{},\"x\":1}}")]
    [InlineData("{\"\":{\"entityTypes\":{\"A\":{\"x\":1}},\"actions\":{}}}")]
    [InlineData("{\"\":{\"entityTypes\":{},\"actions\":{\"a\":{\"x\":1}}}}")]
    [InlineData("{\"\":{\"entityTypes\":{},\"actions\":{\"a\":{\"memberOf\":[{\"id\":\"b\",\"x\":1}]},\"b\":{}}}}")]
    [InlineData("{\"\":{\"entityTypes\":{},\"actions\":{\"a\":{\"appliesTo\":{\"principalTypes\":[],\"resourceTypes\":[],\"x\":1}}}}}")]
    [InlineData("{\"\":{\"entityTypes\":{\"A\":{\"tags\":{\"type\":\"String\",\"x\":1}}},\"actions\":{}}}")]
    [InlineData("{\"\":{\"entityTypes\":{\"A\":{\"shape\":{\"type\":\"Record\",\"attributes\":{\"f\":{\"type\":\"String\",\"x\":1}}}}},\"actions\":{}}}")]
    [InlineData("{\"\":{\"entityTypes\":{},\"actions\":{},\"commonTypes\":{\"T\":{\"type\":\"String\",\"required\":false}}}}")]
    [InlineData("{\"\":{\"entityTypes\":{\"A\":{\"tags\":{\"type\":\"Set\",\"element\":{\"type\":\"String\",\"annotations\":{}}}}},\"actions\":{}}}")]
    public void UnmarshalJson_UnknownMember_Throws(string json)
    {
        Assert.Throws<JsonException>(() => SchemaDocument.UnmarshalJson(json));
    }

    [Theory]
    [InlineData("{\"NS\":{\"entityTypes\":{},\"actions\":{}},\"NS\":{\"entityTypes\":{},\"actions\":{}}}")]
    [InlineData("{\"\":{\"entityTypes\":{},\"actions\":{}},\"\":{\"entityTypes\":{},\"actions\":{}}}")]
    [InlineData("{\"\":{\"entityTypes\":{\"A\":{},\"A\":{}},\"actions\":{}}}")]
    [InlineData("{\"\":{\"entityTypes\":{},\"entityTypes\":{},\"actions\":{}}}")]
    [InlineData("{\"\":{\"entityTypes\":{},\"actions\":{\"a\":{},\"a\":{}}}}")]
    [InlineData("{\"\":{\"entityTypes\":{},\"actions\":{},\"commonTypes\":{\"T\":{\"type\":\"Long\"},\"T\":{\"type\":\"Long\"}}}}")]
    [InlineData("{\"\":{\"entityTypes\":{\"A\":{\"shape\":{\"type\":\"Record\",\"attributes\":{\"f\":{\"type\":\"Long\"},\"f\":{\"type\":\"Long\"}}}}},\"actions\":{}}}")]
    [InlineData("{\"\":{\"entityTypes\":{\"A\":{\"annotations\":{\"x\":\"1\",\"x\":\"2\"}}},\"actions\":{}}}")]
    [InlineData("{\"\":{\"entityTypes\":{\"A\":{\"shape\":{\"type\":\"Record\",\"type\":\"Record\",\"attributes\":{}}}},\"actions\":{}}}")]
    [InlineData("{\"\":{\"entityTypes\":{\"\\ud800\":{}},\"actions\":{}}}")]
    [InlineData("{\"\":{\"entityTypes\":{},\"actions\":{}}} {}")]
    public void UnmarshalJson_InvalidInput_Throws(string json)
    {
        Assert.Throws<JsonException>(() => SchemaDocument.UnmarshalJson(json));
    }

    [Fact]
    public void UnmarshalJson_UnpairedSurrogateChar_Throws()
    {
        string json = "{\"\":{\"entityTypes\":{\"\uD800\":{}},\"actions\":{}}}";

        Assert.Throws<JsonException>(() => SchemaDocument.UnmarshalJson(json));
    }

    [Fact]
    public void UnmarshalJson_DistinctCaseKeys_Accepted()
    {
        const string json = "{\"\":{\"entityTypes\":{\"A\":{},\"a\":{}},\"actions\":{}}}";

        SchemaDocument document = SchemaDocument.UnmarshalJson(json);

        Assert.Equal(2, document.GlobalNamespace.Entities.Count);
    }

    [Fact]
    public void UnmarshalJson_MiscasedMember_Throws()
    {
        const string json = """{"":{"entityTypes":{},"EntityTypes":{"A":{}},"actions":{}}}""";

        Assert.Throws<JsonException>(() => SchemaDocument.UnmarshalJson(json));
    }

    [Fact]
    public void MarshalJson_EmptyRecord_WritesAttributes()
    {
        // Rust Cedar requires "attributes" in a Record type, so it's written even when there are none.
        SchemaDocument document = new()
        {
            GlobalNamespace = new NamespaceDecl
            {
                Entities = new Dictionary<Ident, EntityDecl>
                {
                    [new Ident("A")] = new() { Shape = new RecordType(), Tags = new RecordType() }
                }
            }
        };

        SchemaAssert.JsonEqual(
            """{"":{"entityTypes":{"A":{"shape":{"type":"Record","attributes":{}},"tags":{"type":"Record","attributes":{}}}},"actions":{}}}""",
            document.MarshalJson());
    }

    [Fact]
    public void UnmarshalJson_RecordMissingAttributes_DecodesEmpty()
    {
        // Older cedar-go output omitted "attributes" for empty records, so a Record without it still decodes, unlike in Rust Cedar.
        const string json = """{"":{"entityTypes":{"A":{"shape":{"type":"Record"},"tags":{"type":"Record"}}},"actions":{}}}""";

        SchemaDocument document = SchemaDocument.UnmarshalJson(json);

        EntityDecl entity = document.GlobalNamespace.Entities[new Ident("A")];
        Assert.NotNull(entity.Shape);
        Assert.Empty(entity.Shape.Attributes);
        Assert.Null(entity.ShapeType);
        RecordType tags = Assert.IsType<RecordType>(entity.Tags);
        Assert.Empty(tags.Attributes);
    }
}
