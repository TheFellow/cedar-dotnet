using System;
using System.Buffers;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Cedar.Types;

namespace Cedar.Core.Internal.Json;

internal sealed class CedarValueJsonConverter : JsonConverter<ICedarData>
{
    // A record with one of these keys could be read back as an escaped value instead.
    private static readonly CedarString[] ReservedRecordKeys =
    [
        new CedarString("__entity"),
        new CedarString("__extn")
    ];

    public override ICedarData Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        return ReadElement(document.RootElement);
    }

    public override void Write(Utf8JsonWriter writer, ICedarData value, JsonSerializerOptions options)
    {
        WriteValue(writer, value, options);
    }

    internal static ICedarData ReadElement(JsonElement element)
    {
        ValidateStrict(element);
        return ReadElement(element, validated: true);
    }

    internal static void ValidateStrict(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                HashSet<string> propertyNames = new(StringComparer.Ordinal);
                foreach (JsonProperty property in element.EnumerateObject())
                {
                    string name;
                    try
                    {
                        name = property.Name;
                    }
                    catch (InvalidOperationException exception)
                    {
                        throw new JsonException("Invalid UTF-8 in JSON string.", exception);
                    }

                    if (!propertyNames.Add(name))
                    {
                        throw new JsonException($"Duplicate JSON property name '{name}'.");
                    }

                    ValidateStrict(property.Value);
                }

                break;
            case JsonValueKind.Array:
                foreach (JsonElement item in element.EnumerateArray())
                {
                    ValidateStrict(item);
                }

                break;
            case JsonValueKind.String:
                try
                {
                    _ = element.GetString();
                }
                catch (InvalidOperationException exception)
                {
                    throw new JsonException("Invalid UTF-8 in JSON string.", exception);
                }

                break;
        }
    }

    private static ICedarData ReadElement(JsonElement element, bool validated)
    {
        return element.ValueKind switch
        {
            JsonValueKind.True => CedarBool.True,
            JsonValueKind.False => CedarBool.False,
            JsonValueKind.Number => ReadLong(element),
            JsonValueKind.String => new CedarString(element.GetString()!),
            JsonValueKind.Array => ReadSet(element, validated),
            JsonValueKind.Object => ReadObject(element, validated),
            _ => throw new JsonException($"Unsupported JSON token kind '{element.ValueKind}'.")
        };
    }

    internal static void WriteValue(Utf8JsonWriter writer, ICedarData value, JsonSerializerOptions options)
    {
        switch (value)
        {
            case CedarBool boolean:
                writer.WriteBooleanValue(boolean.Value);
                break;
            case CedarLong integer:
                writer.WriteNumberValue(integer.Value);
                break;
            case CedarString text:
                EnsureWellFormedUtf16(text.Value, "String value");
                writer.WriteStringValue(text.Value);
                break;
            case CedarDecimal decimalValue:
                WriteExtension(writer, "decimal", decimalValue.MarshalCedar()[9..^2]);
                break;
            case CedarDatetime datetime:
                WriteExtension(writer, "datetime", datetime.MarshalCedar()[10..^2]);
                break;
            case CedarDuration duration:
                WriteExtension(writer, "duration", duration.MarshalCedar()[10..^2]);
                break;
            case CedarIpAddress ipAddress:
                WriteExtension(writer, "ip", ipAddress.MarshalCedar()[4..^2]);
                break;
            case CedarPattern pattern:
                WriteExtension(writer, "pattern", pattern.ToPatternText());
                break;
            case CedarSet set:
                writer.WriteStartArray();

                List<byte[]> serializedItems = new(set.Count);
                foreach (ICedarData item in set)
                {
                    serializedItems.Add(JsonSerializer.SerializeToUtf8Bytes<ICedarData>(item, options));
                }

                serializedItems.Sort(static (left, right) => left.AsSpan().SequenceCompareTo(right));
                foreach (byte[] serializedItem in serializedItems)
                {
                    writer.WriteRawValue(serializedItem, skipInputValidation: true);
                }

                writer.WriteEndArray();
                break;
            case CedarRecord record:
                foreach (CedarString reserved in ReservedRecordKeys)
                {
                    if (record.TryGetValue(reserved, out _))
                    {
                        throw new JsonException($"Record uses reserved key \"{reserved.Value}\".");
                    }
                }

                writer.WriteStartObject();
                foreach ((CedarString key, ICedarData item) in record)
                {
                    EnsureWellFormedUtf16(key.Value, "Record key");
                    writer.WritePropertyName(key.Value);
                    WriteValue(writer, item, options);
                }

                writer.WriteEndObject();
                break;
            case EntityUid entityUid:
                EntityUidJsonConverter.WriteExplicit(writer, entityUid);
                break;
            default:
                throw new JsonException($"Unsupported Cedar JSON type '{value.GetType().FullName}'.");
        }
    }

    private static void EnsureWellFormedUtf16(string text, string what)
    {
        ReadOnlySpan<char> remaining = text;
        while (!remaining.IsEmpty)
        {
            OperationStatus status = Rune.DecodeFromUtf16(remaining, out _, out int charsConsumed);
            if (status != OperationStatus.Done)
            {
                throw new JsonException($"{what} contains ill-formed UTF-16 text.");
            }

            remaining = remaining[charsConsumed..];
        }
    }

    private static CedarLong ReadLong(JsonElement element)
    {
        if (element.GetRawText() == "-0")
        {
            throw new JsonException("-0 is not a valid Long.");
        }

        if (!element.TryGetInt64(out long value))
        {
            throw new JsonException("JSON numbers must fit in a signed 64-bit integer.");
        }

        return new CedarLong(value);
    }

    private static CedarSet ReadSet(JsonElement element, bool validated)
    {
        if (!validated)
        {
            ValidateStrict(element);
        }

        List<ICedarData> values = [];
        foreach (JsonElement item in element.EnumerateArray())
        {
            values.Add(ReadElement(item, validated: true));
        }

        return new CedarSet(values);
    }

    private static ICedarData ReadObject(JsonElement element, bool validated)
    {
        // A JSON object is an escape only when "__entity" or "__extn" is its only member
        // (matching Rust Cedar and cedar-go). Otherwise it is a Record. The C#-only implicit
        // {"fn","arg"} extension form is tried only when neither escape key is present.
        if (element.GetPropertyCount() == 1)
        {
            foreach (JsonProperty only in element.EnumerateObject())
            {
                if (only.NameEquals("__entity"))
                {
                    if (TryReadEntityPayload(only.Value, validated, out EntityUid? uid))
                    {
                        return uid!;
                    }
                }
                else if (only.NameEquals("__extn"))
                {
                    if (TryReadExtensionPayload(only.Value, validated, out ICedarData? extension))
                    {
                        return extension!;
                    }
                }

                break;
            }
        }
        else if (!element.TryGetProperty("__entity", out _)
                 && !element.TryGetProperty("__extn", out _)
                 && TryReadImplicitExtension(element, out ICedarData? implicitExtension))
        {
            return implicitExtension!;
        }

        RecordMap values = [];
        foreach (JsonProperty property in element.EnumerateObject())
        {
            values.Add(new CedarString(property.Name), ReadElement(property.Value, validated));
        }

        return new CedarRecord(values);
    }

    private static bool TryReadEntityPayload(JsonElement payload, bool validated, out EntityUid? uid)
    {
        uid = null;
        if (payload.ValueKind != JsonValueKind.Object
            || !payload.TryGetProperty("type", out JsonElement typeElement)
            || typeElement.ValueKind != JsonValueKind.String
            || !payload.TryGetProperty("id", out JsonElement idElement)
            || idElement.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        foreach (JsonProperty member in payload.EnumerateObject())
        {
            if (!member.NameEquals("type") && !member.NameEquals("id"))
            {
                _ = ReadElement(member.Value, validated);
            }
        }

        uid = new EntityUid(
            new EntityType(typeElement.GetString()!),
            new CedarString(idElement.GetString()!));
        return true;
    }

    private static bool TryReadExtensionPayload(JsonElement payload, bool validated, out ICedarData? value)
    {
        value = null;
        if (payload.ValueKind != JsonValueKind.Object
            || !payload.TryGetProperty("fn", out JsonElement functionElement)
            || !payload.TryGetProperty("arg", out JsonElement argumentElement)
            || functionElement.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        string function = functionElement.GetString()!;
        if (!IsSupportedExtension(function))
        {
            throw new JsonException($"Unsupported Cedar extension '{function}'.");
        }

        if (argumentElement.ValueKind != JsonValueKind.String)
        {
            throw new JsonException($"Argument to {function} must be a string.");
        }

        foreach (JsonProperty member in payload.EnumerateObject())
        {
            if (!member.NameEquals("fn") && !member.NameEquals("arg"))
            {
                _ = ReadElement(member.Value, validated);
            }
        }

        value = ParseExtension(function, argumentElement.GetString()!);
        return true;
    }

    private static bool TryReadImplicitExtension(JsonElement element, out ICedarData? value)
    {
        value = null;
        if (!element.TryGetProperty("fn", out JsonElement functionElement)
            || functionElement.ValueKind != JsonValueKind.String
            || !element.TryGetProperty("arg", out JsonElement argumentElement)
            || argumentElement.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = ParseExtension(functionElement.GetString()!, argumentElement.GetString()!);
        return true;
    }

    private static bool IsSupportedExtension(string function)
    {
        return function is "decimal" or "datetime" or "duration" or "ip" or "pattern";
    }

    private static ICedarData ParseExtension(string function, string argument)
    {
        return function switch
        {
            "decimal" => CedarDecimal.Parse(argument),
            "datetime" => CedarDatetime.Parse(argument),
            "duration" => CedarDuration.Parse(argument),
            "ip" => CedarIpAddress.Parse(argument),
            "pattern" => CedarPattern.Parse(argument),
            _ => throw new JsonException($"Unsupported Cedar extension '{function}'.")
        };
    }

    private static void WriteExtension(Utf8JsonWriter writer, string function, string argument)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("__extn");
        writer.WriteStartObject();
        writer.WriteString("fn", function);
        writer.WriteString("arg", argument);
        writer.WriteEndObject();
        writer.WriteEndObject();
    }
}
