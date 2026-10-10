using System.Text.Json;

namespace OrderPro.Modules.Engagement.Application.Banners;

internal static class BannerAudienceJson
{
    public static bool IsUniversal(string? json)
    {
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return true;
            }

            return !HasIds(root, "customerIds") && !HasIds(root, "customerCategoryIds");
        }
        catch (JsonException)
        {
            return true;
        }
    }

    private static bool HasIds(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out JsonElement value) || value.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        return value.EnumerateArray().Any();
    }
}
