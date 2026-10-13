using System.Text.Json;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Policies;

internal static class SalesPolicyRulesParser
{
    public static SalesPolicyRules Parse(string? ruleJson)
    {
        if (string.IsNullOrWhiteSpace(ruleJson))
        {
            return new SalesPolicyRules(string.Empty, 0, null, null);
        }

        try
        {
            using var document = JsonDocument.Parse(ruleJson);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return new SalesPolicyRules(string.Empty, 0, null, null);
            }

            return new SalesPolicyRules(
                ReadString(root, "code"),
                ReadInt(root, "priority") ?? 0,
                ReadDecimal(root, "maxDiscountPercent"),
                ReadInt(root, "maxOffersPerDay"));
        }
        catch (JsonException)
        {
            return new SalesPolicyRules(string.Empty, 0, null, null);
        }
    }

    private static string ReadString(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? (value.GetString() ?? string.Empty).Trim()
            : string.Empty;

    private static int? ReadInt(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out JsonElement value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number))
        {
            return number;
        }

        if (value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), out int parsed))
        {
            return parsed;
        }

        return null;
    }

    private static decimal? ReadDecimal(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out JsonElement value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out decimal number))
        {
            return number;
        }

        if (value.ValueKind == JsonValueKind.String && decimal.TryParse(value.GetString(), out decimal parsed))
        {
            return parsed;
        }

        return null;
    }
}
