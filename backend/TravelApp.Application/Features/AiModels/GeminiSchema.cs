using System.Text.Json.Nodes;

namespace TravelApp.Application.Features.AiModels;

/// <summary>
/// Converts the schema dialect the workflows write for Gemini (upper-case types, <c>format: enum</c>,
/// <c>propertyOrdering</c>) into the strict JSON Schema subset every structured-output provider
/// accepts: lower-case types, <c>enum</c>, every object closed (<c>additionalProperties: false</c>)
/// with all properties required. Count and length limits are dropped (several providers reject
/// them); the prompts already state them in words.
/// </summary>
public static class GeminiSchema
{
    private static readonly HashSet<string> Dropped = ["propertyOrdering", "format", "minItems", "maxItems", "minLength", "maxLength", "minimum", "maximum", "nullable", "example"];

    public static JsonObject ToJsonSchema(JsonNode? gemini)
    {
        if (gemini is not JsonObject source) return new JsonObject { ["type"] = "object", ["properties"] = new JsonObject(), ["required"] = new JsonArray(), ["additionalProperties"] = false };
        return Convert(source);
    }

    private static JsonObject Convert(JsonObject source)
    {
        var result = new JsonObject();
        var type = source["type"]?.GetValue<string>()?.ToLowerInvariant();
        if (type is not null) result["type"] = type;
        if (source["description"] is JsonValue description) result["description"] = description.DeepClone();
        if (source["enum"] is JsonArray values) result["enum"] = values.DeepClone();

        if (type == "object")
        {
            var properties = new JsonObject();
            if (source["properties"] is JsonObject props)
                foreach (var (name, value) in props)
                    if (value is JsonObject child) properties[name] = Convert(child);
            result["properties"] = properties;
            // Strict mode: every property is required (optional ones come back empty instead).
            result["required"] = new JsonArray([.. properties.Select(p => (JsonNode)JsonValue.Create(p.Key)!)]);
            result["additionalProperties"] = false;
        }
        else if (type == "array" && source["items"] is JsonObject items)
        {
            result["items"] = Convert(items);
        }

        foreach (var (name, value) in source)
            if (!result.ContainsKey(name) && !Dropped.Contains(name) && name is not ("properties" or "items" or "required" or "type") && value is not null)
                result[name] = value.DeepClone();
        return result;
    }
}
