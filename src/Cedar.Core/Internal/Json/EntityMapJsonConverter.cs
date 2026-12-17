using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using Cedar.Types;

namespace Cedar.Core.Internal.Json;

internal sealed class EntityMapJsonConverter : JsonConverter<EntityMap>
{
    private readonly EntityJsonConverter _entityConverter = new();

    public override bool HandleNull => true;

    public override EntityMap Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        // cedar-go v1.2.0 through v1.8.0 encoded an empty EntityMap as null.
        // This intentionally differs from Rust Cedar, which rejects null.
        if (reader.TokenType == JsonTokenType.Null)
        {
            return new EntityMap();
        }

        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException("Entity maps must be encoded as arrays.");
        }

        List<Entity> entities = [];
        HashSet<EntityUid> seen = [];

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndArray)
            {
                return new EntityMap(entities);
            }

            Entity entity = _entityConverter.Read(ref reader, typeof(Entity), options);
            if (!seen.Add(entity.Uid))
            {
                throw new JsonException($"Invalid entity: duplicate entity {entity.Uid}.");
            }

            entities.Add(entity);
        }

        throw new JsonException("Unexpected end of JSON while reading an entity map.");
    }

    public override void Write(Utf8JsonWriter writer, EntityMap value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        if (value is null)
        {
            writer.WriteEndArray();
            return;
        }

        foreach (Entity entity in value)
        {
            _entityConverter.Write(writer, entity, options);
        }

        writer.WriteEndArray();
    }
}
