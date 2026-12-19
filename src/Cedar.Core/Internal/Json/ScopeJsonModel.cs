using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Cedar.Ast.Internal;
using Cedar.Types;

namespace Cedar.Core.Internal.Json;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record ScopeJsonModel
{
    [JsonPropertyName("op")]
    public required string Op { get; init; }

    [JsonPropertyName("entity")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public EntityUidJsonModel? Entity { get; init; }

    [JsonPropertyName("entity_type")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? EntityType { get; init; }

    [JsonPropertyName("entities")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [JsonConverter(typeof(NonNullJsonConverter<List<EntityUidJsonModel>>))]
    public List<EntityUidJsonModel>? Entities { get; init; }

    [JsonPropertyName("in")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ScopeInJsonModel? In { get; init; }

    internal static ScopeJsonModel FromAst(IScope scope)
    {
        ArgumentNullException.ThrowIfNull(scope);

        return scope switch
        {
            ScopeAll => new ScopeJsonModel { Op = "All" },
            ScopeEq eq => new ScopeJsonModel
            {
                Op = "==",
                Entity = EntityUidJsonModel.FromEntity(eq.Entity)
            },
            ScopeIn @in => new ScopeJsonModel
            {
                Op = "in",
                Entity = EntityUidJsonModel.FromEntity(@in.Entity)
            },
            // As in Rust Cedar, a set with one entity is written as that entity.
            ScopeInSet { Entities.Length: 1 } single => new ScopeJsonModel
            {
                Op = "in",
                Entity = EntityUidJsonModel.FromEntity(single.Entities[0])
            },
            ScopeInSet inSet => new ScopeJsonModel
            {
                Op = "in",
                Entities = inSet.Entities.Select(EntityUidJsonModel.FromEntity).ToList()
            },
            ScopeIs isScope => new ScopeJsonModel
            {
                Op = "is",
                EntityType = isScope.Type.Value
            },
            ScopeIsIn isIn => new ScopeJsonModel
            {
                Op = "is",
                EntityType = isIn.Type.Value,
                In = new ScopeInJsonModel
                {
                    Entity = EntityUidJsonModel.FromEntity(isIn.Entity)
                }
            },
            _ => throw new JsonException($"Unsupported scope type '{scope.GetType().FullName}'.")
        };
    }

    internal IScope ToPrincipalResourceScope()
    {
        return Op switch
        {
            "All" => new ScopeAll(),
            "==" => new ScopeEq(RequireEntity(Entity, Op).ToEntity()),
            "in" => new ScopeIn(RequireEntity(Entity, Op).ToEntity()),
            "is" => ToIsScope(),
            _ => throw new JsonException($"Unsupported scope op '{Op}'.")
        };
    }

    internal IScope ToActionScope()
    {
        return Op switch
        {
            "All" => new ScopeAll(),
            "==" => new ScopeEq(RequireEntity(Entity, Op).ToEntity()),
            "in" => ToInScope(),
            _ => throw new JsonException($"Unsupported scope op '{Op}'.")
        };
    }

    private IScope ToInScope()
    {
        if (Entity is not null)
        {
            return new ScopeIn(Entity.ToEntity());
        }

        if (Entities is null)
        {
            throw new JsonException("Scope with op 'in' must include 'entity' or 'entities'.");
        }

        return new ScopeInSet(Entities.Select(static model => model.ToEntity()).ToArray());
    }

    private IScope ToIsScope()
    {
        if (string.IsNullOrEmpty(EntityType))
        {
            throw new JsonException("Scope with op 'is' must include 'entity_type'.");
        }

        CedarPath entityType = new(EntityType);
        if (In is null)
        {
            return new ScopeIs(entityType);
        }

        if (In.Entity is null)
        {
            throw new JsonException("Scope with op 'is' has missing or null 'entity' in 'in'.");
        }

        return new ScopeIsIn(entityType, In.Entity.ToEntity());
    }

    private static EntityUidJsonModel RequireEntity(EntityUidJsonModel? entity, string op)
    {
        return entity ?? throw new JsonException($"Scope with op '{op}' must include 'entity'.");
    }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record ScopeInJsonModel
{
    [JsonPropertyName("entity")]
    public EntityUidJsonModel? Entity { get; init; }
}

[JsonConverter(typeof(EntityUidJsonModelConverter))]
internal sealed record EntityUidJsonModel
{
    public required string Type { get; init; }

    public required string Id { get; init; }

    internal static EntityUidJsonModel FromEntity(EntityUid entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        return new EntityUidJsonModel
        {
            Type = entity.Type.Value,
            Id = entity.Id.Value
        };
    }

    internal EntityUid ToEntity()
    {
        return new EntityUid(new EntityType(Type), new CedarString(Id));
    }
}

internal sealed class EntityUidJsonModelConverter : JsonConverter<EntityUidJsonModel>
{
    public override EntityUidJsonModel Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (TryReadImplicit(ref reader, out EntityUidJsonModel? uid))
        {
            return uid;
        }

        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        return EntityUidJsonModel.FromEntity(EntityUidJsonConverter.ReadElement(document.RootElement));
    }

    // The common two-string form needs no DOM or recursive validation. Leave the
    // original reader untouched for explicit UIDs, extra members, and malformed input.
    private static bool TryReadImplicit(ref Utf8JsonReader reader, [NotNullWhen(true)] out EntityUidJsonModel? uid)
    {
        uid = null;
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            return false;
        }

        Utf8JsonReader candidate = reader;
        string? type = null;
        string? id = null;
        while (candidate.Read() && candidate.TokenType == JsonTokenType.PropertyName)
        {
            if (candidate.ValueIsEscaped)
            {
                return false;
            }

            bool readType = type is null && candidate.ValueTextEquals("type"u8);
            if (!readType && (id is not null || !candidate.ValueTextEquals("id"u8)))
            {
                return false;
            }

            if (!candidate.Read() || candidate.TokenType != JsonTokenType.String)
            {
                return false;
            }

            string value;
            try
            {
                value = candidate.GetString()!;
            }
            catch (InvalidOperationException)
            {
                return false;
            }

            if (readType)
            {
                type = value;
            }
            else
            {
                id = value;
            }
        }

        if (candidate.TokenType != JsonTokenType.EndObject || type is null || id is null)
        {
            return false;
        }

        reader = candidate;
        uid = new EntityUidJsonModel { Type = type, Id = id };
        return true;
    }

    public override void Write(Utf8JsonWriter writer, EntityUidJsonModel value, JsonSerializerOptions options)
    {
        EntityUidJsonConverter.WriteImplicit(writer, value.ToEntity());
    }
}
