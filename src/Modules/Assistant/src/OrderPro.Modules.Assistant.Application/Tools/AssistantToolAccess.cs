using System.Text.Json;

namespace OrderPro.Modules.Assistant.Application.Tools;

internal static class AssistantToolAccess
{
    internal const string CustomerAssistantWrite = "customer-assistant:write";
    internal const string CustomerCatalogRead = "customer-catalog:read";
    internal const string CustomerPricingRead = "customer-pricing:read";
    internal const string CustomerCartsWrite = "customer-carts:write";
    internal const string CustomerOrdersRead = "customer-orders:read";
    internal const string CustomerCheckoutWrite = "customer-checkout:write";
    internal const string CustomerFinanceRead = "customer-finance:read";
    internal const string CustomerPromotionsRead = "customer-promotions:read";
    internal const string WriteVisits = "sales-ai:visits:write";
    internal const string VisitorAppAccess = "visitor-app:access";

    internal static bool Allows(string tool, IReadOnlySet<string>? permissions)
    {
        if (permissions is null || permissions.Count == 0)
        {
            return false;
        }

        string[] required = Required(tool);
        return required.Length > 0 && required.All(permissions.Contains);
    }

    internal static IReadOnlyList<object> FilterSchemas(IReadOnlyList<object> schemas, IReadOnlySet<string>? permissions)
    {
        if (permissions is null || permissions.Count == 0)
        {
            return [];
        }

        var visible = new List<object>();
        foreach (object schema in schemas)
        {
            string? name = SchemaName(schema);
            if (name is not null && Allows(name, permissions))
            {
                visible.Add(schema);
            }
        }

        return visible;
    }

    internal static string[] Required(string tool) => tool switch
    {
        "search_products" or "browse_catalog" or "suggest_substitutes" or "list_incoming_stock" or "check_availability"
            => [CustomerAssistantWrite, CustomerCatalogRead],
        "get_product_prices" => [CustomerAssistantWrite, CustomerCatalogRead, CustomerPricingRead],
        "get_cart" or "add_to_cart" or "remove_from_cart" or "fill_cart_from_history" or "fill_shelf_from_filters"
            or "apply_visit_draft_to_cart" or "get_cart_discount_suggestions"
            => [CustomerAssistantWrite, CustomerCartsWrite],
        "get_recent_orders" or "get_order_items" or "get_order_status" or "reorder_to_cart"
            or "get_typical_basket" or "get_neighbourhood_basket" or "suggest_promoted_repeats"
            => [CustomerAssistantWrite, CustomerOrdersRead],
        "preview_checkout" => [CustomerAssistantWrite, CustomerCartsWrite, CustomerCheckoutWrite],
        "get_wallet_and_credit" or "get_credit_terms" => [CustomerAssistantWrite, CustomerFinanceRead],
        "get_cart_discount_hints" => [CustomerAssistantWrite, CustomerCartsWrite, CustomerPromotionsRead],
        "propose_customer_memory" => [CustomerAssistantWrite],
        "get_visit_plan" or "complete_visit_mission" => [CustomerAssistantWrite, VisitorAppAccess],
        "get_sales_policy_summary" or "detect_sales_opportunities" or "list_personalized_offers"
            or "generate_personalized_offers" or "apply_personalized_offer" or "reject_personalized_offer"
            or "request_credit_offer" or "get_daily_briefing" or "get_scheduled_visit" or "complete_scheduled_visit"
            => [CustomerAssistantWrite, WriteVisits],
        "schedule_visit_followup" => [CustomerAssistantWrite],
        _ => []
    };

    private static string? SchemaName(object schema)
    {
        if (schema is Dictionary<string, object> bag)
        {
            if (bag.TryGetValue("function", out object? function)
                && function is Dictionary<string, object> body
                && body.TryGetValue("name", out object? nested))
            {
                return nested as string ?? JsonSerializer.Serialize(nested).Trim('"');
            }

            if (bag.TryGetValue("name", out object? top))
            {
                return top as string ?? JsonSerializer.Serialize(top).Trim('"');
            }
        }

        System.Reflection.PropertyInfo? property = schema.GetType().GetProperty("name")
            ?? schema.GetType().GetProperty("Name");
        return property?.GetValue(schema) as string;
    }
}
