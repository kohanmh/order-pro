using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OrderPro.Modules.Assistant.Application.Assistant;

/// <summary>
/// Removes branch stock counts from tool JSON and error text before they reach the customer or model.
/// </summary>
internal static partial class AssistantStockPrivacy
{
    private static readonly HashSet<string> StockFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "available", "availableQuantity", "onHand", "onHandQuantity", "reserved", "quarantined",
        "warehouseCount", "stock", "stockQuantity", "inventory", "inventoryQuantity", "branchAvailable",
        "remainingQuantity", "lotNumber", "warehouseId", "inStock"
    };

    private static readonly HashSet<string> IncomingFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "quantity", "receiptNumber"
    };

    internal static string Redact(string? toolName, string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return json ?? "{}";
        }

        try
        {
            var node = JsonNode.Parse(json);
            if (node is null)
            {
                return RedactText(json);
            }

            bool incoming = string.Equals(toolName, "list_incoming_stock", StringComparison.OrdinalIgnoreCase);
            RedactNode(node, incoming);
            return node.ToJsonString(new JsonSerializerOptions(JsonSerializerDefaults.Web));
        }
        catch (JsonException)
        {
            return RedactText(json);
        }
    }

    internal static string RedactText(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text ?? string.Empty;
        }

        return StockNumberRegex().Replace(text, "$1");
    }

    private static void RedactNode(JsonNode node, bool incoming)
    {
        if (node is JsonObject obj)
        {
            string[] remove =
            [
                .. obj.Select(property => property.Key)
                    .Where(key => StockFields.Contains(key) || incoming && IncomingFields.Contains(key))
            ];
            foreach (string key in remove)
            {
                obj.Remove(key);
            }

            foreach (KeyValuePair<string, JsonNode?> property in obj.ToArray())
            {
                if (property.Value is JsonValue value
                    && value.TryGetValue(out string? text)
                    && text is not null)
                {
                    string redacted = RedactText(text);
                    if (!string.Equals(redacted, text, StringComparison.Ordinal))
                    {
                        obj[property.Key] = redacted;
                    }
                }
                else if (property.Value is not null)
                {
                    RedactNode(property.Value, incoming);
                }
            }

            return;
        }

        if (node is JsonArray array)
        {
            foreach (JsonNode? item in array)
            {
                if (item is not null)
                {
                    RedactNode(item, incoming);
                }
            }
        }
    }

    [GeneratedRegex(
        @"(موجودی|availableQuantity|available|onHand|on-hand)\s*[:＝]?\s*[0-9\u06F0-\u06F9]+(?:[.,][0-9\u06F0-\u06F9]+)?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled)]
    private static partial Regex StockNumberRegex();
}
