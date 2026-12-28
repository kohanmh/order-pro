using System.Text.Json;

namespace OrderPro.Modules.Assistant.Application.Tools;

internal static class AssistantDiscountSuggestionSummary
{
    public static string Summarize(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            if (!root.TryGetProperty("suggestions", out JsonElement suggestions)
                || suggestions.ValueKind != JsonValueKind.Array)
            {
                return json;
            }

            var compact = new List<object>();
            foreach (JsonElement suggestion in suggestions.EnumerateArray())
            {
                compact.Add(new
                {
                    suggestionId = Read(suggestion, "suggestionId"),
                    vendorBranchId = Read(suggestion, "vendorBranchId"),
                    suggestionKind = Read(suggestion, "suggestionKind"),
                    additionalPurchaseGrossMinorUnits = ReadNumber(suggestion, "additionalPurchaseGrossMinorUnits"),
                    incrementalSavingsGrossMinorUnits = ReadNumber(suggestion, "incrementalSavingsGrossMinorUnits"),
                    additionalPayableMinorUnits = ReadNumber(suggestion, "additionalPayableMinorUnits"),
                    actions = ReadActions(suggestion)
                });
            }

            return JsonSerializer.Serialize(new
            {
                status = Read(root, "status"),
                suggestions = compact
            });
        }
        catch (JsonException)
        {
            return json;
        }
    }

    private static object[] ReadActions(JsonElement suggestion)
    {
        if (!suggestion.TryGetProperty("actions", out JsonElement actions)
            || actions.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return
        [
            .. actions.EnumerateArray().Select(action => (object)new
            {
                productId = Read(action, "productId"),
                productName = Read(action, "productName"),
                currentQuantity = ReadNumber(action, "currentQuantity"),
                targetQuantity = ReadNumber(action, "targetQuantity"),
                suggestedQuantity = ReadNumber(action, "suggestedQuantity")
            })
        ];
    }

    private static string? Read(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) ? value.ToString() : null;

    private static long? ReadNumber(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out JsonElement value))
        {
            return null;
        }

        if (value.TryGetInt64(out long integer))
        {
            return integer;
        }

        return value.TryGetDecimal(out decimal amount) ? decimal.ToInt64(decimal.Truncate(amount)) : null;
    }
}
