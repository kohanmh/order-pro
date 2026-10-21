using System.Text.Json;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;

namespace OrderPro.Modules.Assistant.Infrastructure.Catalog;

internal static class AssistantCatalogHits
{
    public static IReadOnlyList<AssistantProductHit> Parse(string json, int limit)
    {
        using var document = JsonDocument.Parse(json);
        JsonElement items = ResolveItems(document.RootElement);
        if (items.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var hits = new List<AssistantProductHit>();
        foreach (JsonElement item in items.EnumerateArray().Take(Math.Clamp(limit, 1, 24)))
        {
            Guid id = ResolveProductId(item);
            if (id == Guid.Empty)
            {
                continue;
            }

            hits.Add(new AssistantProductHit(
                id,
                ResolveName(item),
                ResolveBrand(item),
                ResolvePrice(item),
                ResolveInStock(item)));
        }

        return hits;
    }

    private static JsonElement ResolveItems(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Array)
        {
            return root;
        }

        if (root.TryGetProperty("items", out JsonElement direct))
        {
            return direct;
        }

        if (root.TryGetProperty("data", out JsonElement data) && data.TryGetProperty("items", out JsonElement nested))
        {
            return nested;
        }

        return root;
    }

    private static Guid ResolveProductId(JsonElement item)
    {
        if (item.TryGetProperty("id", out JsonElement idNode) && idNode.TryGetGuid(out Guid parsed))
        {
            return parsed;
        }

        if (item.TryGetProperty("productId", out JsonElement pid) && pid.TryGetGuid(out Guid productId))
        {
            return productId;
        }

        return Guid.Empty;
    }

    private static string ResolveName(JsonElement item) =>
        item.TryGetProperty("name", out JsonElement name) ? name.GetString() ?? string.Empty : string.Empty;

    private static string? ResolveBrand(JsonElement item)
    {
        if (item.TryGetProperty("brandName", out JsonElement brand))
        {
            return brand.GetString();
        }

        if (item.TryGetProperty("brand", out JsonElement brand2))
        {
            if (brand2.ValueKind == JsonValueKind.String)
            {
                return brand2.GetString();
            }

            if (brand2.ValueKind == JsonValueKind.Object
                && brand2.TryGetProperty("name", out JsonElement nested)
                && nested.ValueKind == JsonValueKind.String)
            {
                return nested.GetString();
            }
        }

        return null;
    }

    private static decimal? ResolvePrice(JsonElement item)
    {
        if (item.TryGetProperty("price", out JsonElement price) && price.TryGetDecimal(out decimal amount))
        {
            return amount;
        }

        if (item.TryGetProperty("basePrice", out JsonElement basePrice) && basePrice.TryGetDecimal(out decimal catalogPrice))
        {
            return catalogPrice;
        }

        return null;
    }

    private static bool ResolveInStock(JsonElement item) =>
        !item.TryGetProperty("inStock", out JsonElement stock) || stock.ValueKind != JsonValueKind.False;
}
