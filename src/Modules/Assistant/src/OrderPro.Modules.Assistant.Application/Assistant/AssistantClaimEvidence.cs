using System.Text.Json;
using OrderPro.Modules.Assistant.Application.Abstractions.Safety;
using OrderPro.Modules.Assistant.Application.Abstractions.Tools;
using OrderPro.Modules.Assistant.Application.Ordering;

namespace OrderPro.Modules.Assistant.Application.Assistant;

internal static class AssistantClaimEvidence
{
    private static readonly HashSet<string> CartTools = new(StringComparer.OrdinalIgnoreCase)
    {
        "add_to_cart", "remove_from_cart", "reorder_to_cart", "fill_cart_from_history",
        "fill_shelf_from_filters", "apply_personalized_offer", "apply_visit_draft_to_cart"
    };

    internal static ClaimEvidence Accumulate(ClaimEvidence current, AssistantToolResult tool)
    {
        if (!tool.Success || !TryParse(tool.ResultJson, out JsonElement root))
        {
            return current;
        }

        bool cart = current.CartMutated
            || CartTools.Contains(tool.Name) && AssistantCartMutation.HasChangeEvidence(tool.ResultJson);
        bool order = current.OrderPlaced || HasOrder(root);
        bool price = current.HasPriceEvidence || HasBoundPrice(root);
        bool stock = current.HasStockEvidence || HasOrderability(root);
        bool offer = current.HasOfferEvidence || HasConfirmedOffer(root);
        return new ClaimEvidence(cart, order, price, stock, offer);
    }

    private static bool HasOrder(JsonElement root) =>
        HasText(root, "orderId") || HasText(root, "orderNumber");

    private static bool HasBoundPrice(JsonElement root)
    {
        if (HasNumber(root, "payableMinorUnits") || HasNumber(root, "totalAmount") || HasNumber(root, "finalUnitPrice") || HasNumber(root, "price"))
        {
            return HasText(root, "productId") || HasText(root, "cartId") || HasText(root, "id") || HasItems(root);
        }

        return HasItems(root) && ItemsHave(root, item =>
            (HasNumber(item, "price") || HasNumber(item, "finalUnitPrice") || HasNumber(item, "totalAmount"))
            && (HasText(item, "productId") || HasText(item, "orderId") || HasText(item, "id")));
    }

    private static bool HasOrderability(JsonElement root) =>
        HasText(root, "orderabilityStatus")
        || HasItems(root) && ItemsHave(root, item => HasText(item, "orderabilityStatus"));

    private static bool HasConfirmedOffer(JsonElement root) =>
        root.TryGetProperty("discountConfirmed", out JsonElement flag) && flag.ValueKind == JsonValueKind.True
        || HasItems(root) && ItemsHave(root, item =>
            item.TryGetProperty("discountConfirmed", out JsonElement confirmed) && confirmed.ValueKind == JsonValueKind.True
            || HasText(item, "offerId") && HasNumber(item, "suggestedQuantity"));

    private static bool HasItems(JsonElement root) =>
        root.ValueKind == JsonValueKind.Object
        && root.TryGetProperty("items", out JsonElement items)
        && items.ValueKind == JsonValueKind.Array
        && items.GetArrayLength() > 0;

    private static bool ItemsHave(JsonElement root, Func<JsonElement, bool> predicate)
    {
        if (!root.TryGetProperty("items", out JsonElement items) || items.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        foreach (JsonElement item in items.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Object && predicate(item))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasText(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out JsonElement value)
        && value.ValueKind == JsonValueKind.String
        && !string.IsNullOrWhiteSpace(value.GetString());

    private static bool HasNumber(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out JsonElement value)
        && value.ValueKind == JsonValueKind.Number;

    private static bool TryParse(string json, out JsonElement root)
    {
        root = default;
        try
        {
            using var document = JsonDocument.Parse(json);
            root = document.RootElement.Clone();
            return root.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
