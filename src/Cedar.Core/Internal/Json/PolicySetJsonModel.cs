using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cedar.Core.Internal.Json;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record PolicySetJsonModel
{
    [JsonPropertyName("staticPolicies")]
    [JsonPropertyOrder(0)]
    public SortedDictionary<string, PolicyJsonModel?>? StaticPolicies { get; init; }

    [JsonPropertyName("templates")]
    [JsonPropertyOrder(1)]
    public JsonElement Templates { get; init; }

    [JsonPropertyName("templateLinks")]
    [JsonPropertyOrder(2)]
    public JsonElement TemplateLinks { get; init; }

    internal void Validate()
    {
        if (StaticPolicies is null)
        {
            throw new JsonException("\"staticPolicies\" is missing or null");
        }

        foreach (KeyValuePair<string, PolicyJsonModel?> entry in StaticPolicies)
        {
            if (entry.Value is null)
            {
                throw new JsonException($"policy \"{entry.Key}\" must not be null");
            }
        }

        if (Templates.ValueKind is JsonValueKind.Null)
        {
            throw new JsonException("\"templates\" must not be null");
        }

        if (TemplateLinks.ValueKind is JsonValueKind.Null)
        {
            throw new JsonException("\"templateLinks\" must not be null");
        }

        if (Templates.ValueKind is not JsonValueKind.Undefined and not JsonValueKind.Object)
        {
            throw new JsonException("\"templates\" must be an object");
        }

        if (TemplateLinks.ValueKind is not JsonValueKind.Undefined and not JsonValueKind.Array)
        {
            throw new JsonException("\"templateLinks\" must be an array");
        }

        bool hasTemplates = false;
        if (Templates.ValueKind is JsonValueKind.Object)
        {
            JsonElement.ObjectEnumerator templates = Templates.EnumerateObject();
            hasTemplates = templates.MoveNext();
        }

        if (hasTemplates ||
            TemplateLinks.ValueKind is JsonValueKind.Array && TemplateLinks.GetArrayLength() > 0)
        {
            throw new JsonException("templates and template links are not supported");
        }
    }
}
