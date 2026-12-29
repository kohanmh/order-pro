using System.Text.Json;
using OrderPro.Modules.Assistant.Application.Tools;

namespace OrderPro.Modules.Assistant.ContractTests;

public sealed class AssistantToolContractTests
{
    private static readonly string[] ToolNames =
    [
        "search_products", "browse_catalog", "get_product_prices", "get_cart", "add_to_cart", "remove_from_cart",
        "get_recent_orders", "get_order_items", "get_order_status", "reorder_to_cart",
        "get_typical_basket", "get_neighbourhood_basket", "fill_cart_from_history",
        "fill_shelf_from_filters", "suggest_promoted_repeats", "get_wallet_and_credit",
        "get_cart_discount_hints", "get_cart_discount_suggestions", "propose_customer_memory", "get_sales_policy_summary",
        "detect_sales_opportunities", "list_personalized_offers", "generate_personalized_offers",
        "apply_personalized_offer", "reject_personalized_offer", "preview_checkout",
        "get_visit_plan", "complete_visit_mission", "check_availability", "suggest_substitutes",
        "list_incoming_stock", "get_credit_terms", "request_credit_offer", "schedule_visit_followup",
        "get_daily_briefing", "get_scheduled_visit", "apply_visit_draft_to_cart", "complete_scheduled_visit"
    ];

    public static TheoryData<string> RegisteredTools
    {
        get
        {
            var data = new TheoryData<string>();
            foreach (string name in ToolNames)
            {
                data.Add(name);
            }

            return data;
        }
    }

    [Fact]
    public void Registry_keeps_the_previous_thirty_eight_tools()
    {
        var registry = new AssistantToolRegistry(
            null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!);
        string[] schemaNames =
        [
            .. registry.Schemas
                .Select(SchemaName)
                .Where(name => name is not null)
                .Cast<string>()
        ];

        Assert.Equal(38, ToolNames.Length);
        Assert.Equal(38, schemaNames.Length);
        Assert.Equal(
            ToolNames.OrderBy(name => name, StringComparer.Ordinal),
            schemaNames.OrderBy(name => name, StringComparer.Ordinal));
        Assert.All(ToolNames, name => Assert.True(registry.IsKnown(name)));
        Assert.False(registry.IsKnown("checkout_now"));
    }

    [Theory]
    [MemberData(nameof(RegisteredTools))]
    public void Each_registered_tool_has_access_consent_and_result_rules(string tool)
    {
        var registry = new AssistantToolRegistry(
            null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!);

        Assert.True(registry.IsKnown(tool));
        Assert.NotEmpty(AssistantToolAccess.Required(tool));
        Assert.False(AssistantToolAccess.Allows(tool, null));
        if (AssistantToolConsent.NeedsConsent(tool))
        {
            Assert.False(AssistantToolConsent.Allows(tool, "فقط وضعیت را بگو", [], false));
        }

        Assert.False(AssistantToolRegistry.ReadSuccess(tool, "{}"));
        Assert.False(AssistantToolRegistry.ReadSuccess(tool, """{"success":false}"""));
        Assert.False(AssistantToolRegistry.ReadSuccess(tool, """{"status":"unavailable"}"""));
    }

    private static string? SchemaName(object schema)
    {
        string json = JsonSerializer.Serialize(schema);
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.TryGetProperty("function", out JsonElement function)
            && function.TryGetProperty("name", out JsonElement name))
        {
            return name.GetString();
        }

        return document.RootElement.TryGetProperty("name", out JsonElement direct) ? direct.GetString() : null;
    }
}
