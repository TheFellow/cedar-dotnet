using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Cedar.Schema;
using Cedar.Types;

namespace Cedar.Schema.Internal;

internal static class SchemaJsonConverter
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly JsonSerializerOptions Options = CreateOptions();

    public static string Serialize(SchemaDocument schema)
    {
        ArgumentNullException.ThrowIfNull(schema);

        SortedDictionary<string, JsonNamespaceModel> root = new(StringComparer.Ordinal);
        if (HasBareDeclarations(schema.GlobalNamespace))
        {
            root.Add(string.Empty, ToJsonNamespace(schema.GlobalNamespace));
        }

        List<string> names = new(schema.Namespaces.Keys);
        names.Sort(StringComparer.Ordinal);
        for (int index = 0; index < names.Count; index++)
        {
            string name = names[index];
            root.Add(name, ToJsonNamespace(schema.Namespaces[name]));
        }

        return JsonSerializer.Serialize(root, Options);
    }

    public static SchemaDocument Deserialize(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        byte[] utf8;
        try
        {
            utf8 = StrictUtf8.GetBytes(json);
        }
        catch (EncoderFallbackException exception)
        {
            throw new JsonException("invalid UTF-16 in JSON input", exception);
        }

        Dictionary<string, JsonNamespaceModel> root = JsonSerializer.Deserialize<Dictionary<string, JsonNamespaceModel>>(utf8, Options)
            ?? throw new JsonException("Expected a JSON object.");

        NamespaceDecl globalNamespace = new();
        Dictionary<string, NamespaceDecl> namespaces = new(StringComparer.Ordinal);

        foreach (KeyValuePair<string, JsonNamespaceModel> pair in root)
        {
            NamespaceDecl declaration = FromJsonNamespace(pair.Key, pair.Value);
            if (pair.Key.Length == 0)
            {
                if (declaration.Annotations.Count > 0)
                {
                    throw new JsonException("annotations are not allowed on the empty namespace");
                }

                globalNamespace = declaration;
            }
            else
            {
                namespaces.Add(pair.Key, declaration);
            }
        }

        return new SchemaDocument
        {
            GlobalNamespace = globalNamespace,
            Namespaces = namespaces
        };
    }

    private static JsonNamespaceModel ToJsonNamespace(NamespaceDecl declaration)
    {
        SortedDictionary<string, JsonEntityTypeModel> entityTypes = new(StringComparer.Ordinal);
        SortedDictionary<string, JsonActionModel> actions = new(StringComparer.Ordinal);
        JsonNamespaceModel model = new()
        {
            EntityTypes = entityTypes,
            Actions = actions
        };

        if (declaration.Annotations.Count > 0)
        {
            model.Annotations = ToJsonAnnotations(declaration.Annotations);
        }

        if (declaration.CommonTypes.Count > 0)
        {
            model.CommonTypes = new SortedDictionary<string, JsonCommonTypeModel>(StringComparer.Ordinal);
            foreach (Ident name in SortedIdents(declaration.CommonTypes.Keys))
            {
                CommonTypeDecl commonType = declaration.CommonTypes[name];
                JsonCommonTypeModel jsonType = ToJsonType(commonType.Type, static jt => new JsonCommonTypeModel
                {
                    Type = jt.Type,
                    Element = jt.Element,
                    Attributes = jt.Attributes,
                    Name = jt.Name
                });

                if (commonType.Annotations.Count > 0)
                {
                    jsonType.Annotations = ToJsonAnnotations(commonType.Annotations);
                }

                model.CommonTypes.Add(name.Value, jsonType);
            }
        }

        foreach (Ident name in SortedIdents(declaration.Entities.Keys))
        {
            EntityDecl entity = declaration.Entities[name];
            JsonEntityTypeModel jsonEntity = new();

            if (entity.Annotations.Count > 0)
            {
                jsonEntity.Annotations = ToJsonAnnotations(entity.Annotations);
            }

            if (entity.ParentTypes.Count > 0)
            {
                jsonEntity.MemberOfTypes = [];
                for (int index = 0; index < entity.ParentTypes.Count; index++)
                {
                    jsonEntity.MemberOfTypes.Add(entity.ParentTypes[index].Value);
                }
            }

            if (entity.Shape is not null)
            {
                jsonEntity.Shape = ToJsonRecordType(entity.Shape);
            }
            else if (entity.ShapeType is not null)
            {
                jsonEntity.Shape = ToJsonType(entity.ShapeType);
            }

            if (entity.Tags is not null)
            {
                jsonEntity.Tags = ToJsonType(entity.Tags);
            }

            entityTypes.Add(name.Value, jsonEntity);
        }

        foreach (Ident name in SortedIdents(declaration.Enums.Keys))
        {
            EnumDecl enumDecl = declaration.Enums[name];
            JsonEntityTypeModel jsonEnum = new()
            {
                Enum = new List<string>(enumDecl.Values)
            };

            if (enumDecl.Annotations.Count > 0)
            {
                jsonEnum.Annotations = ToJsonAnnotations(enumDecl.Annotations);
            }

            entityTypes.Add(name.Value, jsonEnum);
        }

        List<string> actionNames = new(declaration.Actions.Keys);
        actionNames.Sort(StringComparer.Ordinal);
        for (int index = 0; index < actionNames.Count; index++)
        {
            string name = actionNames[index];
            ActionDecl action = declaration.Actions[name];
            JsonActionModel jsonAction = new();

            if (action.Annotations.Count > 0)
            {
                jsonAction.Annotations = ToJsonAnnotations(action.Annotations);
            }

            if (action.Parents.Count > 0)
            {
                jsonAction.MemberOf = [];
                for (int parentIndex = 0; parentIndex < action.Parents.Count; parentIndex++)
                {
                    ParentRef parent = action.Parents[parentIndex];
                    jsonAction.MemberOf.Add(new JsonActionParentModel
                    {
                        Id = parent.Id,
                        Type = parent.Type?.Value
                    });
                }
            }

            if (action.AppliesTo is not null)
            {
                // Rust Cedar requires both lists, so write them even when empty.
                List<string> principalTypes = [];
                List<string> resourceTypes = [];
                JsonAppliesToModel appliesTo = new()
                {
                    PrincipalTypes = principalTypes,
                    ResourceTypes = resourceTypes
                };
                for (int entityIndex = 0; entityIndex < action.AppliesTo.Principals.Count; entityIndex++)
                {
                    principalTypes.Add(action.AppliesTo.Principals[entityIndex].Value);
                }

                for (int entityIndex = 0; entityIndex < action.AppliesTo.Resources.Count; entityIndex++)
                {
                    resourceTypes.Add(action.AppliesTo.Resources[entityIndex].Value);
                }

                if (action.AppliesTo.ContextRecord is { Attributes.Count: > 0 })
                {
                    appliesTo.Context = ToJsonType(action.AppliesTo.ContextRecord);
                }
                else if (action.AppliesTo.ContextPath is not null)
                {
                    appliesTo.Context = ToJsonType(action.AppliesTo.ContextPath);
                }

                jsonAction.AppliesTo = appliesTo;
            }

            actions.Add(name, jsonAction);
        }

        return model;
    }

    private static NamespaceDecl FromJsonNamespace(string namespaceName, JsonNamespaceModel model)
    {
        // As in Rust Cedar, "entityTypes" and "actions" are required.
        if (model is null)
        {
            throw new JsonException($"namespace \"{namespaceName}\": \"entityTypes\" is missing or null");
        }

        SortedDictionary<string, JsonEntityTypeModel> entityTypes = model.EntityTypes
            ?? throw new JsonException($"namespace \"{namespaceName}\": \"entityTypes\" is missing or null");
        SortedDictionary<string, JsonActionModel> jsonActions = model.Actions
            ?? throw new JsonException($"namespace \"{namespaceName}\": \"actions\" is missing or null");

        Dictionary<Ident, CommonTypeDecl> commonTypes = [];
        if (model.CommonTypes is not null)
        {
            foreach (KeyValuePair<string, JsonCommonTypeModel> pair in model.CommonTypes)
            {
                commonTypes.Add(new Ident(pair.Key), new CommonTypeDecl
                {
                    Type = FromJsonType(pair.Value),
                    Annotations = FromJsonAnnotations(pair.Value.Annotations)
                });
            }
        }

        Dictionary<Ident, EntityDecl> entities = [];
        Dictionary<Ident, EnumDecl> enums = [];
        foreach (KeyValuePair<string, JsonEntityTypeModel> pair in entityTypes)
        {
            if (pair.Value.Enum is not null)
            {
                if (pair.Value.Enum.Count == 0)
                {
                    throw new JsonException($"entity type \"{pair.Key}\": enum must have at least one value");
                }

                if (pair.Value.MemberOfTypes is not null || pair.Value.Shape is not null || pair.Value.Tags is not null)
                {
                    throw new JsonException($"entity type \"{pair.Key}\": an enum cannot have \"memberOfTypes\", \"shape\", or \"tags\"");
                }

                enums.Add(new Ident(pair.Key), new EnumDecl
                {
                    Annotations = FromJsonAnnotations(pair.Value.Annotations),
                    Values = pair.Value.Enum
                });
                continue;
            }

            List<EntityType> parentTypes = [];
            if (pair.Value.MemberOfTypes is not null)
            {
                for (int index = 0; index < pair.Value.MemberOfTypes.Count; index++)
                {
                    parentTypes.Add(new EntityType(pair.Value.MemberOfTypes[index]));
                }
            }

            RecordType? shape = null;
            SchemaType? shapeType = null;
            if (pair.Value.Shape is not null)
            {
                SchemaType parsedShape;
                try
                {
                    parsedShape = FromJsonType(pair.Value.Shape);
                }
                catch (JsonException exception)
                {
                    throw new JsonException($"entity \"{pair.Key}\" shape: {exception.Message}", exception);
                }

                if (parsedShape is RecordType record)
                {
                    shape = record;
                }
                else
                {
                    shapeType = parsedShape;
                }
            }

            entities.Add(new Ident(pair.Key), new EntityDecl
            {
                Annotations = FromJsonAnnotations(pair.Value.Annotations),
                ParentTypes = parentTypes,
                Shape = shape,
                ShapeType = shapeType,
                Tags = pair.Value.Tags is null ? null : FromJsonType(pair.Value.Tags)
            });
        }

        Dictionary<string, ActionDecl> actions = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, JsonActionModel> pair in jsonActions)
        {
            List<ParentRef> parents = [];
            if (pair.Value.MemberOf is not null)
            {
                for (int index = 0; index < pair.Value.MemberOf.Count; index++)
                {
                    JsonActionParentModel parent = pair.Value.MemberOf[index];
                    parents.Add(new ParentRef(parent.Type is null ? null : new EntityType(parent.Type), parent.Id));
                }
            }

            AppliesToDecl? appliesTo = null;
            if (pair.Value.AppliesTo is not null)
            {
                // Rust Cedar requires "principalTypes" and "resourceTypes", but they may be
                // missing or null here, because cedar-go previously wrote empty ones as null.
                List<EntityType> principals = [];
                List<string>? principalTypes = pair.Value.AppliesTo.PrincipalTypes;
                if (principalTypes is not null)
                {
                    for (int index = 0; index < principalTypes.Count; index++)
                    {
                        principals.Add(new EntityType(principalTypes[index]));
                    }
                }

                List<EntityType> resources = [];
                List<string>? resourceTypes = pair.Value.AppliesTo.ResourceTypes;
                if (resourceTypes is not null)
                {
                    for (int index = 0; index < resourceTypes.Count; index++)
                    {
                        resources.Add(new EntityType(resourceTypes[index]));
                    }
                }

                SchemaType? contextType = pair.Value.AppliesTo.Context is null
                    ? null
                    : FromJsonType(pair.Value.AppliesTo.Context);

                appliesTo = new AppliesToDecl
                {
                    Principals = principals,
                    Resources = resources,
                    ContextRecord = contextType as RecordType,
                    ContextPath = contextType as TypeRef
                };
            }

            actions.Add(pair.Key, new ActionDecl
            {
                Annotations = FromJsonAnnotations(pair.Value.Annotations),
                Parents = parents,
                AppliesTo = appliesTo
            });
        }

        return new NamespaceDecl
        {
            Annotations = FromJsonAnnotations(model.Annotations),
            Entities = entities,
            Enums = enums,
            Actions = actions,
            CommonTypes = commonTypes
        };
    }

    private static JsonTypeModel ToJsonType(SchemaType type)
    {
        return ToJsonType(type, static value => value);
    }

    private static T ToJsonType<T>(SchemaType type, Func<JsonTypeModel, T> projector)
        where T : JsonTypeModel
    {
        JsonTypeModel model = type switch
        {
            StringType => new JsonTypeModel { Type = "String" },
            LongType => new JsonTypeModel { Type = "Long" },
            BoolType => new JsonTypeModel { Type = "Boolean" },
            ExtensionType extension => new JsonTypeModel { Type = "Extension", Name = extension.Name.Value },
            SetType setType => new JsonTypeModel { Type = "Set", Element = ToJsonType(setType.Element) },
            RecordType recordType => ToJsonRecordType(recordType),
            EntityTypeRef entityTypeRef => new JsonTypeModel { Type = "Entity", Name = entityTypeRef.Name.Value },
            TypeRef typeRef => new JsonTypeModel { Type = "EntityOrCommon", Name = typeRef.Name },
            _ => throw new InvalidOperationException($"Unknown schema type: {type.GetType().FullName}")
        };

        return projector(model);
    }

    private static JsonTypeModel ToJsonRecordType(RecordType recordType)
    {
        JsonTypeModel model = new()
        {
            Type = "Record",
            // Always non-null so "attributes" is written even when empty; Rust Cedar requires it.
            Attributes = new SortedDictionary<string, JsonAttributeModel>(StringComparer.Ordinal)
        };

        List<string> names = new(recordType.Attributes.Keys);
        names.Sort(StringComparer.Ordinal);
        for (int index = 0; index < names.Count; index++)
        {
            string name = names[index];
            AttributeDecl attribute = recordType.Attributes[name];
            JsonAttributeModel jsonAttribute = ToJsonType(attribute.Type, static jt => new JsonAttributeModel
            {
                Type = jt.Type,
                Element = jt.Element,
                Attributes = jt.Attributes,
                Name = jt.Name
            });

            if (attribute.Optional)
            {
                jsonAttribute.Required = false;
            }

            if (attribute.Annotations.Count > 0)
            {
                jsonAttribute.Annotations = ToJsonAnnotations(attribute.Annotations);
            }

            model.Attributes.Add(name, jsonAttribute);
        }

        return model;
    }

    private static SchemaType FromJsonType(JsonTypeModel model)
    {
        string type = CheckTypeMembers(model);
        return type switch
        {
            "String" => new StringType(),
            "Long" => new LongType(),
            "Boolean" => new BoolType(),
            "Extension" => new ExtensionType(new Ident(model.Name!)),
            "Set" => new SetType(FromJsonType(model.Element ?? throw new JsonException("Set type missing element."))),
            "Record" => FromJsonRecordType("record", model),
            "Entity" => new EntityTypeRef(new EntityType(model.Name!)),
            "EntityOrCommon" => new TypeRef(model.Name!),
            _ => new TypeRef(type)
        };
    }

    // CheckTypeMembers checks a type's members as Rust Cedar does: "type" is
    // required; an Entity, Extension, or EntityOrCommon type must have a
    // non-empty "name"; and a member that doesn't belong to the type's kind is
    // rejected: only a Set may have "element", only a Record may have
    // "attributes", and only an Entity, Extension, or EntityOrCommon type may
    // have "name".
    private static string CheckTypeMembers(JsonTypeModel model)
    {
        string? type = model.Type;
        if (string.IsNullOrEmpty(type))
        {
            throw new JsonException("missing \"type\"");
        }

        if (type is "Entity" or "Extension" or "EntityOrCommon" && string.IsNullOrEmpty(model.Name))
        {
            throw new JsonException($"type \"{type}\" requires \"name\"");
        }

        string? allowed = type switch
        {
            "Set" => "element",
            "Record" => "attributes",
            "Entity" or "Extension" or "EntityOrCommon" => "name",
            _ => null
        };

        if (model.Element is not null && allowed != "element")
        {
            throw new JsonException($"type \"{type}\" cannot have \"element\"");
        }

        if (model.Attributes is not null && allowed != "attributes")
        {
            throw new JsonException($"type \"{type}\" cannot have \"attributes\"");
        }

        if (!string.IsNullOrEmpty(model.Name) && allowed != "name")
        {
            throw new JsonException($"type \"{type}\" cannot have \"name\"");
        }

        return type;
    }

    // FromJsonRecordType decodes a Record type. Rust Cedar requires "attributes",
    // but it may be missing here, because cedar-go (and hence this port)
    // previously omitted it when there were no attributes.
    private static RecordType FromJsonRecordType(string context, JsonTypeModel model)
    {
        Dictionary<string, AttributeDecl> attributes = new(StringComparer.Ordinal);
        if (model.Attributes is not null)
        {
            foreach (KeyValuePair<string, JsonAttributeModel> pair in model.Attributes)
            {
                JsonTypeModel attributeType = new()
                {
                    Type = pair.Value.Type,
                    Element = pair.Value.Element,
                    Attributes = pair.Value.Attributes,
                    Name = pair.Value.Name
                };

                attributes.Add(pair.Key, new AttributeDecl
                {
                    Type = FromJsonType(attributeType),
                    Optional = pair.Value.Required.HasValue && !pair.Value.Required.Value,
                    Annotations = FromJsonAnnotations(pair.Value.Annotations)
                });
            }
        }

        return new RecordType
        {
            Attributes = attributes
        };
    }

    private static SortedDictionary<string, string> ToJsonAnnotations(IReadOnlyList<SchemaAnnotation> annotations)
    {
        SortedDictionary<string, string> result = new(StringComparer.Ordinal);
        for (int index = 0; index < annotations.Count; index++)
        {
            SchemaAnnotation annotation = annotations[index];
            result.Add(annotation.Key.Value, annotation.Value);
        }

        return result;
    }

    private static IReadOnlyList<SchemaAnnotation> FromJsonAnnotations(IReadOnlyDictionary<string, string>? annotations)
    {
        if (annotations is null || annotations.Count == 0)
        {
            return Array.Empty<SchemaAnnotation>();
        }

        List<string> names = new(annotations.Keys);
        names.Sort(StringComparer.Ordinal);

        List<SchemaAnnotation> result = new(names.Count);
        for (int index = 0; index < names.Count; index++)
        {
            string name = names[index];
            result.Add(new SchemaAnnotation(new Ident(name), annotations[name]));
        }

        return result;
    }

    private static bool HasBareDeclarations(NamespaceDecl declaration)
    {
        return declaration.Entities.Count > 0 || declaration.Enums.Count > 0 || declaration.Actions.Count > 0 || declaration.CommonTypes.Count > 0;
    }

    private static List<Ident> SortedIdents(IEnumerable<Ident> values)
    {
        List<Ident> result = new(values);
        result.Sort(static (left, right) => StringComparer.Ordinal.Compare(left.Value, right.Value));
        return result;
    }

    private static JsonSerializerOptions CreateOptions()
    {
        return new JsonSerializerOptions
        {
            // Reject duplicate member names at every level, as cedar-go's encoding/json/v2 decoding does.
            AllowDuplicateProperties = false,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            // Reject unknown members at every level, as Rust Cedar does. Unlike Rust Cedar,
            // null members remain accepted and are treated as missing or as the default value.
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            Converters = { new OrdinalSortedDictionaryConverterFactory() }
        };
    }

    /// <summary>
    /// Forces <see cref="SortedDictionary{TKey,TValue}"/> with string keys to use
    /// <see cref="StringComparer.Ordinal"/> during deserialization. Without this,
    /// System.Text.Json creates instances with the default culture-sensitive comparer,
    /// which treats control characters and null bytes as ignorable under ICU globalization,
    /// causing key collisions.
    /// </summary>
    private sealed class OrdinalSortedDictionaryConverterFactory : JsonConverterFactory
    {
        public override bool CanConvert(Type typeToConvert)
        {
            return typeToConvert.IsGenericType
                && typeToConvert.GetGenericTypeDefinition() == typeof(SortedDictionary<,>)
                && typeToConvert.GetGenericArguments()[0] == typeof(string);
        }

        public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
        {
            Type valueType = typeToConvert.GetGenericArguments()[1];
            Type converterType = typeof(OrdinalSortedDictionaryConverter<>).MakeGenericType(valueType);
            return (JsonConverter)Activator.CreateInstance(converterType)!;
        }
    }

    private sealed class OrdinalSortedDictionaryConverter<TValue> : JsonConverter<SortedDictionary<string, TValue>>
    {
        public override SortedDictionary<string, TValue> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.StartObject)
            {
                throw new JsonException("Expected start of object.");
            }

            SortedDictionary<string, TValue> result = new(StringComparer.Ordinal);
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndObject)
                {
                    return result;
                }

                string key = reader.GetString() ?? throw new JsonException("Dictionary key was null.");
                reader.Read();
                TValue value = JsonSerializer.Deserialize<TValue>(ref reader, options)!;
                if (result.ContainsKey(key))
                {
                    throw new JsonException($"duplicate member name \"{key}\"");
                }

                result.Add(key, value);
            }

            throw new JsonException("Unexpected end of JSON.");
        }

        public override void Write(Utf8JsonWriter writer, SortedDictionary<string, TValue> value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            foreach (KeyValuePair<string, TValue> pair in value)
            {
                writer.WritePropertyName(pair.Key);
                JsonSerializer.Serialize(writer, pair.Value, options);
            }

            writer.WriteEndObject();
        }
    }

    private sealed class EnumValuesConverter : JsonConverter<List<string>>
    {
        public EnumValuesConverter()
        {
        }

        public override bool HandleNull => true;

        public override List<string> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Null)
            {
                throw new JsonException("enum must not be null");
            }

            if (reader.TokenType != JsonTokenType.StartArray)
            {
                throw new JsonException("enum must be an array");
            }

            List<string> values = [];
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndArray)
                {
                    return values;
                }

                if (reader.TokenType == JsonTokenType.Null)
                {
                    throw new JsonException("enum values must not be null");
                }

                if (reader.TokenType != JsonTokenType.String)
                {
                    throw new JsonException("enum values must be strings");
                }

                values.Add(reader.GetString()!);
            }

            throw new JsonException("Unexpected end of JSON.");
        }

        public override void Write(Utf8JsonWriter writer, List<string> value, JsonSerializerOptions options)
        {
            ArgumentNullException.ThrowIfNull(value);

            writer.WriteStartArray();
            for (int index = 0; index < value.Count; index++)
            {
                writer.WriteStringValue(value[index]);
            }

            writer.WriteEndArray();
        }
    }

    private class JsonNamespaceModel
    {
        [JsonPropertyName("entityTypes")]
        public SortedDictionary<string, JsonEntityTypeModel>? EntityTypes { get; set; }

        [JsonPropertyName("actions")]
        public SortedDictionary<string, JsonActionModel>? Actions { get; set; }

        [JsonPropertyName("commonTypes")]
        public SortedDictionary<string, JsonCommonTypeModel>? CommonTypes { get; set; }

        [JsonPropertyName("annotations")]
        public SortedDictionary<string, string>? Annotations { get; set; }
    }

    private class JsonEntityTypeModel
    {
        [JsonPropertyName("memberOfTypes")]
        public List<string>? MemberOfTypes { get; set; }

        [JsonPropertyName("shape")]
        public JsonTypeModel? Shape { get; set; }

        [JsonPropertyName("tags")]
        public JsonTypeModel? Tags { get; set; }

        [JsonPropertyName("annotations")]
        public SortedDictionary<string, string>? Annotations { get; set; }

        [JsonPropertyName("enum")]
        [JsonConverter(typeof(EnumValuesConverter))]
        public List<string>? Enum { get; set; }
    }

    private class JsonActionModel
    {
        [JsonPropertyName("memberOf")]
        public List<JsonActionParentModel>? MemberOf { get; set; }

        [JsonPropertyName("appliesTo")]
        public JsonAppliesToModel? AppliesTo { get; set; }

        [JsonPropertyName("annotations")]
        public SortedDictionary<string, string>? Annotations { get; set; }
    }

    private class JsonActionParentModel
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("type")]
        public string? Type { get; set; }
    }

    private class JsonAppliesToModel
    {
        [JsonPropertyName("principalTypes")]
        public List<string>? PrincipalTypes { get; set; }

        [JsonPropertyName("resourceTypes")]
        public List<string>? ResourceTypes { get; set; }

        [JsonPropertyName("context")]
        public JsonTypeModel? Context { get; set; }
    }

    private class JsonTypeModel
    {
        [JsonPropertyName("type")]
        [JsonPropertyOrder(0)]
        public string? Type { get; set; }

        [JsonPropertyName("element")]
        [JsonPropertyOrder(1)]
        public JsonTypeModel? Element { get; set; }

        [JsonPropertyName("attributes")]
        [JsonPropertyOrder(2)]
        public SortedDictionary<string, JsonAttributeModel>? Attributes { get; set; }

        [JsonPropertyName("name")]
        [JsonPropertyOrder(3)]
        public string? Name { get; set; }
    }

    private sealed class JsonCommonTypeModel : JsonTypeModel
    {
        [JsonPropertyName("annotations")]
        [JsonPropertyOrder(4)]
        public SortedDictionary<string, string>? Annotations { get; set; }
    }

    private sealed class JsonAttributeModel : JsonTypeModel
    {
        [JsonPropertyName("required")]
        [JsonPropertyOrder(4)]
        public bool? Required { get; set; }

        [JsonPropertyName("annotations")]
        [JsonPropertyOrder(5)]
        public SortedDictionary<string, string>? Annotations { get; set; }
    }
}
