using System.Text.Json;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;

namespace OrderPro.Modules.Assistant.Infrastructure.Pricing;

internal static class AssistantOfferMerger
{
    public static IReadOnlyList<AssistantProductHit> Merge(IReadOnlyList<AssistantProductHit> products, string offersJson)
    {
        if (products.Count == 0 || string.IsNullOrWhiteSpace(offersJson))
        {
            return products;
        }

        Dictionary<Guid, Offer> offers = ReadOffers(offersJson);
        if (offers.Count == 0)
        {
            return products;
        }

        return [.. products.Select(product =>
        {
            if (!offers.TryGetValue(product.ProductId, out Offer? offer))
            {
                return product;
            }

            return product with
            {
                Price = offer.FinalPrice ?? offer.SellPrice ?? product.Price,
                VendorPrice = offer.SellPrice ?? product.VendorPrice,
                VendorProductId = offer.VendorProductId ?? product.VendorProductId,
                Currency = offer.Currency ?? product.Currency,
                SkipReason = offer.SkipReason ?? product.SkipReason
            };
        })];
    }

    public static IReadOnlyList<AssistantProductHit> WithSkipReason(
        IReadOnlyList<AssistantProductHit> products,
        string skipReason) =>
        [.. products.Select(product => product with { SkipReason = skipReason })];

    private static Dictionary<Guid, Offer> ReadOffers(string json)
    {
        var map = new Dictionary<Guid, Offer>();
        using var document = JsonDocument.Parse(json);
        JsonElement items = ResolveItems(document.RootElement);
        if (items.ValueKind != JsonValueKind.Array)
        {
            return map;
        }

        foreach (JsonElement row in items.EnumerateArray())
        {
            if (!TryGuid(row, "productId", out Guid productId) && !TryGuid(row, "ProductId", out productId))
            {
                continue;
            }

            string? skip = ReadString(row, "skipReason") ?? ReadString(row, "SkipReason");
            decimal? sellPrice = null;
            decimal? finalPrice = null;
            Guid? vendorProductId = null;
            string? currency = null;
            if ((row.TryGetProperty("offer", out JsonElement offerNode) || row.TryGetProperty("Offer", out offerNode))
                && offerNode.ValueKind is JsonValueKind.Object)
            {
                sellPrice = ReadDecimal(offerNode, "sellPrice") ?? ReadDecimal(offerNode, "SellPrice");
                if ((offerNode.TryGetProperty("price", out JsonElement priceNode) || offerNode.TryGetProperty("Price", out priceNode))
                    && priceNode.ValueKind == JsonValueKind.Object)
                {
                    finalPrice = ReadDecimal(priceNode, "finalPrice") ?? ReadDecimal(priceNode, "FinalPrice");
                }

                if (TryGuid(offerNode, "vendorProductId", out Guid vendor) || TryGuid(offerNode, "VendorProductId", out vendor))
                {
                    vendorProductId = vendor;
                }

                currency = ReadString(offerNode, "currency") ?? ReadString(offerNode, "Currency");
            }

            map[productId] = new Offer(sellPrice, finalPrice, vendorProductId, currency, skip);
        }

        return map;
    }

    private static JsonElement ResolveItems(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Array)
        {
            return root;
        }

        if (root.TryGetProperty("items", out JsonElement items) || root.TryGetProperty("Items", out items))
        {
            return items;
        }

        if (root.TryGetProperty("data", out JsonElement data)
            && (data.TryGetProperty("items", out JsonElement nested) || data.TryGetProperty("Items", out nested)))
        {
            return nested;
        }

        return root;
    }

    private static bool TryGuid(JsonElement element, string name, out Guid id)
    {
        id = Guid.Empty;
        return element.TryGetProperty(name, out JsonElement value)
            && value.ValueKind == JsonValueKind.String
            && Guid.TryParse(value.GetString(), out id);
    }

    private static string? ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static decimal? ReadDecimal(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.TryGetDecimal(out decimal amount)
            ? amount
            : null;

    private sealed record Offer(
        decimal? SellPrice,
        decimal? FinalPrice,
        Guid? VendorProductId,
        string? Currency,
        string? SkipReason);
}
