using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cedar.Core.Internal.Json;

internal sealed class NonNullJsonConverter<T> : JsonConverter<T> where T : class
{
    public override bool HandleNull => true;

    public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            throw new JsonException("must not be null");
        }

        return JsonSerializer.Deserialize<T>(ref reader, options)
            ?? throw new JsonException("must not be null");
    }

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
    {
        JsonSerializer.Serialize(writer, value, options);
    }
}
