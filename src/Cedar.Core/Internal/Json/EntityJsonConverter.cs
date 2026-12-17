using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Cedar.Types;

namespace Cedar.Core.Internal.Json;

internal sealed class EntityJsonConverter : JsonConverter<Entity>
{
    public override Entity Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        JsonElement root = document.RootElement;

        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("Entity values must be JSON objects.");
        }

        HashSet<string> memberNames = new(StringComparer.Ordinal);
        JsonElement? uidElement = null;
        JsonElement? parentsElement = null;
        JsonElement? attributesElement = null;
        JsonElement? tagsElement = null;

        foreach (JsonProperty property in root.EnumerateObject())
        {
            if (!memberNames.Add(property.Name))
            {
                throw new JsonException($"Invalid entity: duplicate member \"{property.Name}\".");
            }

            switch (property.Name)
            {
                case "uid":
                    uidElement = property.Value;
                    break;
                case "parents":
                    parentsElement = property.Value;
                    break;
                case "attrs":
                    attributesElement = property.Value;
                    break;
                case "tags":
                    tagsElement = property.Value;
                    break;
            }
        }

        if (uidElement is null || uidElement.Value.ValueKind == JsonValueKind.Null)
        {
            throw new JsonException("Invalid entity: \"uid\" is missing or null.");
        }

        if (parentsElement is null || parentsElement.Value.ValueKind == JsonValueKind.Null)
        {
            throw new JsonException("Invalid entity: \"parents\" is missing or null.");
        }

        if (attributesElement is null || attributesElement.Value.ValueKind == JsonValueKind.Null)
        {
            throw new JsonException("Invalid entity: \"attrs\" is missing or null.");
        }

        if (tagsElement is not null && tagsElement.Value.ValueKind == JsonValueKind.Null)
        {
            throw new JsonException("Invalid entity: \"tags\" is null.");
        }

        EntityUid uid = EntityUidJsonConverter.ReadElement(uidElement.Value);
        EntityUidSet parents = ReadParents(parentsElement.Value);
        CedarRecord attributes = ReadRecord(attributesElement.Value, "attrs");
        CedarRecord tags = tagsElement is null
            ? new CedarRecord()
            : ReadRecord(tagsElement.Value, "tags");

        return new Entity(uid, parents, attributes, tags);
    }

    public override void Write(Utf8JsonWriter writer, Entity value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("uid");
        EntityUidJsonConverter.WriteImplicit(writer, value.Uid);

        writer.WritePropertyName("parents");
        writer.WriteStartArray();
        foreach (EntityUid parent in value.Parents.OrderBy(static item => item.Type.Value, StringComparer.Ordinal).ThenBy(static item => item.Id.Value, StringComparer.Ordinal))
        {
            EntityUidJsonConverter.WriteImplicit(writer, parent);
        }

        writer.WriteEndArray();

        writer.WritePropertyName("attrs");
        CedarValueJsonConverter.WriteValue(writer, value.Attributes, options);

        writer.WritePropertyName("tags");
        CedarValueJsonConverter.WriteValue(writer, value.Tags, options);

        writer.WriteEndObject();
    }

    private static EntityUidSet ReadParents(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("Entity parents must be encoded as an array.");
        }

        return new EntityUidSet(element.EnumerateArray().Select(EntityUidJsonConverter.ReadElement));
    }

    private static CedarRecord ReadRecord(JsonElement element, string propertyName)
    {
        ICedarData value = CedarValueJsonConverter.ReadElement(element);
        return value as CedarRecord ?? throw new JsonException($"Entity {propertyName} must be a JSON object.");
    }
}
