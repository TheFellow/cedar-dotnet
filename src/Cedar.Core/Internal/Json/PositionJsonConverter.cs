using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cedar.Core.Internal.Json;

internal sealed class PositionJsonConverter : JsonConverter<Position>
{
    public override Position Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("Expected a Position object.");
        }

        string filename = string.Empty;
        int offset = 0;
        int line = 0;
        int column = 0;
        var seen = new HashSet<string>(StringComparer.Ordinal);

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                return new Position(filename, offset, line, column);
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException("Expected a Position member name.");
            }

            string name = reader.GetString()!;
            if (!seen.Add(name))
            {
                throw new JsonException($"duplicate member \"{name}\" in Position");
            }

            if (!reader.Read())
            {
                throw new JsonException("Expected a Position member value.");
            }

            switch (name)
            {
                case "filename":
                    filename = reader.TokenType switch
                    {
                        JsonTokenType.String => reader.GetString()!,
                        JsonTokenType.Null => string.Empty,
                        _ => throw new JsonException("Position filename must be a string or null."),
                    };
                    break;
                case "offset":
                    offset = ReadInt32OrZero(ref reader, name);
                    break;
                case "line":
                    line = ReadInt32OrZero(ref reader, name);
                    break;
                case "column":
                    column = ReadInt32OrZero(ref reader, name);
                    break;
                default:
                    SkipRejectingDuplicates(ref reader);
                    break;
            }
        }

        throw new JsonException("Expected the end of a Position object.");
    }

    public override void Write(Utf8JsonWriter writer, Position value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString("filename", value.Filename ?? string.Empty);
        writer.WriteNumber("offset", value.Offset);
        writer.WriteNumber("line", value.Line);
        writer.WriteNumber("column", value.Column);
        writer.WriteEndObject();
    }

    private static int ReadInt32OrZero(ref Utf8JsonReader reader, string name)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return 0;
        }

        if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out int value))
        {
            return value;
        }

        throw new JsonException($"Position {name} must be a 32-bit integer or null.");
    }

    private static void SkipRejectingDuplicates(ref Utf8JsonReader reader)
    {
        if (reader.TokenType == JsonTokenType.StartObject)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndObject)
                {
                    return;
                }

                if (reader.TokenType != JsonTokenType.PropertyName)
                {
                    throw new JsonException("Expected an object member name.");
                }

                string name = reader.GetString()!;
                if (!seen.Add(name))
                {
                    throw new JsonException($"duplicate member \"{name}\"");
                }

                if (!reader.Read())
                {
                    throw new JsonException("Expected an object member value.");
                }

                SkipRejectingDuplicates(ref reader);
            }

            throw new JsonException("Expected the end of an object.");
        }

        if (reader.TokenType == JsonTokenType.StartArray)
        {
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndArray)
                {
                    return;
                }

                SkipRejectingDuplicates(ref reader);
            }

            throw new JsonException("Expected the end of an array.");
        }
    }
}
