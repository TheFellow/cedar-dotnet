using System;
using System.Buffers;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cedar.Types;

[JsonConverter(typeof(CedarPatternJsonConverter))]
public sealed record CedarPattern : CedarValue
{
    private readonly PatternComponent[] _components;

    public CedarPattern(params object[] components)
    {
        _components = NormalizeComponents(components);
    }

    private CedarPattern(PatternComponent[] components, bool alreadyNormalized)
    {
        _components = components;
    }

    public static CedarPattern Parse(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        List<object> components = [];
        StringBuilder literal = new();
        bool escaped = false;

        foreach (char character in value)
        {
            if (escaped)
            {
                literal.Append(character);
                escaped = false;
                continue;
            }

            if (character == '\\')
            {
                escaped = true;
                continue;
            }

            if (character == '*')
            {
                if (literal.Length > 0)
                {
                    components.Add(literal.ToString());
                    literal.Clear();
                }

                components.Add(Wildcard.Instance);
                continue;
            }

            literal.Append(character);
        }

        if (escaped)
        {
            literal.Append('\\');
        }

        if (literal.Length > 0 || components.Count == 0)
        {
            components.Add(literal.ToString());
        }

        return new CedarPattern([.. components]);
    }

    public CedarPattern AddWildcard()
    {
        List<PatternComponent> components = CreateBuilderComponents();
        AppendWildcard(components);
        return new CedarPattern([.. components], alreadyNormalized: true);
    }

    public CedarPattern AddLiteral(string literal)
    {
        ArgumentNullException.ThrowIfNull(literal);

        List<PatternComponent> components = CreateBuilderComponents();
        AppendLiteral(components, literal);
        return new CedarPattern([.. components], alreadyNormalized: true);
    }

    public bool Match(CedarString value)
    {
        return MatchCore(value.Value);
    }

    private bool MatchCore(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        int position = 0;

        for (int index = 0; index < _components.Length; index++)
        {
            PatternComponent component = _components[index];
            string literal = component.Literal;

            if (!component.Wildcard)
            {
                // Only a pattern's first component has no wildcard before it.
                if (!value.AsSpan(position).StartsWith(literal.AsSpan(), StringComparison.Ordinal))
                {
                    return false;
                }

                position += literal.Length;
            }
            else if (literal.Length == 0)
            {
                // A trailing wildcard matches whatever is left.
                return true;
            }
            else if (index == _components.Length - 1)
            {
                return value.AsSpan(position).EndsWith(literal.AsSpan(), StringComparison.Ordinal);
            }
            else
            {
                int found = value.IndexOf(literal, position, StringComparison.Ordinal);
                if (found < 0)
                {
                    return false;
                }

                position = found + literal.Length;
            }
        }

        return position == value.Length;
    }

    public override string MarshalCedar()
    {
        StringBuilder builder = new();
        builder.Append('"');

        foreach (PatternComponent component in _components)
        {
            if (component.Wildcard)
            {
                builder.Append('*');
            }

            if (component.Literal.Length > 0)
            {
                builder.Append(CedarString.EscapeCharAll(component.Literal).Replace("*", "\\*", StringComparison.Ordinal));
            }
        }

        builder.Append('"');
        return builder.ToString();
    }

    public bool Equals(CedarPattern? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null || _components.Length != other._components.Length)
        {
            return false;
        }

        for (int index = 0; index < _components.Length; index++)
        {
            if (_components[index] != other._components[index])
            {
                return false;
            }
        }

        return true;
    }

    public override int GetHashCode()
    {
        return CedarHash.ForString(nameof(CedarPattern), ToPatternText());
    }

    public string ToPatternText()
    {
        StringBuilder builder = new();

        foreach (PatternComponent component in _components)
        {
            if (component.Wildcard)
            {
                builder.Append('*');
            }

            if (component.Literal.Length > 0)
            {
                builder.Append(component.Literal.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("*", "\\*", StringComparison.Ordinal));
            }
        }

        return builder.ToString();
    }

    internal void WriteJson(Utf8JsonWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);

        writer.WriteStartArray();

        foreach (PatternComponent component in _components)
        {
            if (component.Wildcard)
            {
                writer.WriteStringValue("Wildcard");
            }

            if (!component.Wildcard || component.Literal.Length > 0)
            {
                EnsureWellFormedUtf16(component.Literal);
                writer.WriteStartObject();
                writer.WriteString("Literal", component.Literal);
                writer.WriteEndObject();
            }
        }

        writer.WriteEndArray();
    }

    internal static CedarPattern ReadJson(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("Pattern arrays must be JSON arrays.");
        }

        List<object> values = [];
        foreach (JsonElement component in element.EnumerateArray())
        {
            switch (component.ValueKind)
            {
                case JsonValueKind.String:
                    string stringValue = GetStringStrict(component);
                    if (!string.Equals(stringValue, "Wildcard", StringComparison.Ordinal))
                    {
                        throw new JsonException($"Invalid pattern component string '{stringValue}'.");
                    }

                    values.Add(Wildcard.Instance);
                    break;
                case JsonValueKind.Object:
                    string? propertyName = null;
                    JsonElement propertyValue = default;
                    int propertyCount = 0;

                    foreach (JsonProperty property in component.EnumerateObject())
                    {
                        propertyCount++;
                        propertyName = GetNameStrict(property);
                        propertyValue = property.Value;
                    }

                    if (propertyCount != 1 || !string.Equals(propertyName, "Literal", StringComparison.Ordinal) || propertyValue.ValueKind != JsonValueKind.String)
                    {
                        throw new JsonException("Pattern literal components must be objects with only a 'Literal' string property.");
                    }

                    values.Add(GetStringStrict(propertyValue));
                    break;
                default:
                    throw new JsonException("Pattern components must be either the string 'Wildcard' or an object with a 'Literal' string property.");
            }
        }

        return new CedarPattern([.. values]);
    }

    private static void EnsureWellFormedUtf16(string literal)
    {
        ReadOnlySpan<char> remaining = literal;
        while (!remaining.IsEmpty)
        {
            OperationStatus status = Rune.DecodeFromUtf16(remaining, out _, out int charsConsumed);
            if (status != OperationStatus.Done)
            {
                throw new JsonException("Pattern literal contains ill-formed UTF-16 text.");
            }

            remaining = remaining[charsConsumed..];
        }
    }

    private static string GetStringStrict(JsonElement element)
    {
        try
        {
            return element.GetString()!;
        }
        catch (InvalidOperationException exception)
        {
            throw new JsonException("Invalid UTF-8 in JSON string.", exception);
        }
    }

    private static string GetNameStrict(JsonProperty property)
    {
        try
        {
            return property.Name;
        }
        catch (InvalidOperationException exception)
        {
            throw new JsonException("Invalid UTF-8 in JSON string.", exception);
        }
    }

    private List<PatternComponent> CreateBuilderComponents()
    {
        return [.. _components];
    }

    private static PatternComponent[] NormalizeComponents(IEnumerable<object> components)
    {
        List<PatternComponent> normalized = [];

        foreach (object component in components)
        {
            switch (component)
            {
                case string literal:
                    AppendLiteral(normalized, literal);
                    break;
                case CedarString literal:
                    AppendLiteral(normalized, literal.Value);
                    break;
                case Wildcard:
                    AppendWildcard(normalized);
                    break;
                default:
                    throw new ArgumentException($"Unexpected pattern component type: {component.GetType().FullName}", nameof(components));
            }
        }

        return [.. normalized];
    }

    private static void AppendLiteral(List<PatternComponent> components, string literal)
    {
        if (literal.Length == 0)
        {
            return;
        }

        if (components.Count == 0)
        {
            components.Add(new PatternComponent(false, literal));
            return;
        }

        PatternComponent last = components[^1];
        components[^1] = new PatternComponent(last.Wildcard, last.Literal + literal);
    }

    private static void AppendWildcard(List<PatternComponent> components)
    {
        if (components.Count == 0 || components[^1].Literal.Length > 0)
        {
            components.Add(new PatternComponent(true, string.Empty));
        }
    }

    private readonly record struct PatternComponent(bool Wildcard, string Literal);
}
