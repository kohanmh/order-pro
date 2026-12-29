using System.Text.Json;

namespace OrderPro.Modules.Assistant.Application.Ordering;

/// <summary>
/// Separates transport success from a real cart change. A cart id, a replay
/// flag, an empty list, or malformed JSON is not evidence that this call
/// changed the cart.
/// </summary>
internal static class AssistantCartMutation
{
    internal static bool HasChangeEvidence(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            return HasChangeEvidence(document.RootElement);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    internal static bool HasChangeEvidence(JsonElement root)
    {
        JsonElement payload = Unwrap(root);
        if (payload.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        return HasAddedLines(payload) || HasAddedLines(ReadObject(payload, "result"));
    }

    internal static string Outcome(JsonElement root)
    {
        JsonElement payload = Unwrap(root);
        bool added = HasAddedLines(payload) || HasAddedLines(ReadObject(payload, "result"));
        bool skipped = HasItems(payload, "skipped") || HasItems(payload, "Skipped")
            || HasItems(ReadObject(payload, "result"), "skipped");
        bool replayed = ReadBool(payload, "replayed") == true || ReadBool(payload, "Replayed") == true;
        if (replayed && added)
        {
            return "replayed";
        }

        if (added && skipped)
        {
            return "partial";
        }

        if (added)
        {
            return "complete";
        }

        if (skipped)
        {
            return "rejected";
        }

        if (replayed)
        {
            return "unknown";
        }

        return "unchanged";
    }

    private static bool HasAddedLines(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        return HasPositiveAdded(element, "added") || HasPositiveAdded(element, "Added");
    }

    private static bool HasPositiveAdded(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out JsonElement added) || added.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        foreach (JsonElement line in added.EnumerateArray())
        {
            if (line.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            if (!TryReadGuid(line, out _))
            {
                continue;
            }

            int quantity = ReadInt(line, "quantity") ?? ReadInt(line, "Quantity") ?? ReadInt(line, "addedQuantity") ?? 0;
            if (quantity > 0)
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasItems(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out JsonElement value)
        && value.ValueKind == JsonValueKind.Array
        && value.GetArrayLength() > 0;

    private static JsonElement ReadObject(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out JsonElement value)
            ? value
            : default;

    private static JsonElement Unwrap(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty("result", out JsonElement nested)
            && nested.ValueKind == JsonValueKind.Object
            && (nested.TryGetProperty("added", out _) || nested.TryGetProperty("Added", out _)))
        {
            return nested;
        }

        return root;
    }

    private static bool? ReadBool(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out JsonElement value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null
        };
    }

    private static int? ReadInt(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.TryGetInt32(out int number) ? number : null;

    private static bool TryReadGuid(JsonElement element, out Guid id)
    {
        id = Guid.Empty;
        foreach (string name in new[] { "productId", "ProductId", "product_id" })
        {
            if (element.TryGetProperty(name, out JsonElement value)
                && value.ValueKind == JsonValueKind.String
                && Guid.TryParse(value.GetString(), out id)
                && id != Guid.Empty)
            {
                return true;
            }
        }

        return false;
    }
}
