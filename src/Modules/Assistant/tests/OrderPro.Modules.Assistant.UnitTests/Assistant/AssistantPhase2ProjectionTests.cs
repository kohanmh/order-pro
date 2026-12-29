using System.Text.Json;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Application.Tools;

namespace OrderPro.Modules.Assistant.UnitTests.Assistant;

public sealed class AssistantPhase2ProjectionTests
{
    private static readonly Guid Id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    public static TheoryData<string> Tools =>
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

    [Theory]
    [MemberData(nameof(Tools))]
    public void Each_tool_rejects_malformed_payload(string tool)
    {
        string compact = ToolResultModelProjection.Compact(tool, "{}", "not-json");
        Assert.Contains("invalid_result", compact, StringComparison.Ordinal);
        Assert.DoesNotContain("\"success\":true", compact, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Tools))]
    public void Each_tool_keeps_dependency_failure_distinct_from_success(string tool)
    {
        string compact = ToolResultModelProjection.Compact(tool, "{}", """{"success":false,"error":"DependencyUnavailable"}""");
        Assert.Contains("\"success\":false", compact, StringComparison.Ordinal);
        Assert.Contains("DependencyUnavailable", compact, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Tools))]
    public void Each_tool_keeps_a_successful_contract_field(string tool)
    {
        string compact = ToolResultModelProjection.Compact(tool, "{}", SuccessPayload(tool));
        using var document = JsonDocument.Parse(compact);
        Assert.Equal(tool, document.RootElement.GetProperty("tool").GetString());
        Assert.DoesNotContain("availableQuantity", compact, StringComparison.OrdinalIgnoreCase);
        Assert.True(compact.Length < 12000);
    }

    [Fact]
    public void Discount_suggestions_keep_actions_and_payable_amount()
    {
        string summarized = AssistantDiscountSuggestionSummary.Summarize(
            JsonSerializer.Serialize(new
            {
                status = "available",
                suggestions = new[]
                {
                    new
                    {
                        suggestionId = Id,
                        actions = new[] { new { productId = Id, targetQuantity = 12 } },
                        additionalPayableMinorUnits = 1500
                    }
                }
            }));
        string compact = ToolResultModelProjection.Compact("get_cart_discount_suggestions", "{}", summarized);
        Assert.Contains("suggestions", compact, StringComparison.Ordinal);
        Assert.Contains("targetQuantity", compact, StringComparison.Ordinal);
        Assert.Contains("1500", compact, StringComparison.Ordinal);
    }

    [Fact]
    public void Discount_suggestions_keep_tier_basis_reward_and_target()
    {
        string summarized = AssistantDiscountSuggestionSummary.Summarize(
            JsonSerializer.Serialize(new
            {
                status = "available",
                suggestions = new[]
                {
                    new
                    {
                        suggestionId = Id,
                        actions = new[] { new { productId = Id, targetQuantity = 12 } },
                        additionalPayableMinorUnits = 1500,
                        reasons = new[]
                        {
                            new
                            {
                                type = "independent_discount",
                                discountId = Id,
                                tierId = Id,
                                calculationBasis = "Carton",
                                rewardKind = "GiftChoice",
                                targetCartonShare = 5
                            }
                        }
                    }
                }
            }));
        Assert.Contains("Carton", summarized, StringComparison.Ordinal);
        Assert.Contains("GiftChoice", summarized, StringComparison.Ordinal);
        Assert.Contains("tierId", summarized, StringComparison.Ordinal);
        Assert.Contains("targetQuantity", summarized, StringComparison.Ordinal);
    }

    [Fact]
    public void Typical_basket_array_keeps_quantity_and_purchase_counts()
    {
        string raw = JsonSerializer.Serialize(new[] { new { productId = Id, quantity = 12, seenIn = 4, occasionCount = 6 } });
        string compact = ToolResultModelProjection.Compact("get_typical_basket", "{}", raw);
        Assert.Contains("\"quantity\":12", compact, StringComparison.Ordinal);
        Assert.Contains("\"seenIn\":4", compact, StringComparison.Ordinal);
        Assert.DoesNotContain("invalid_result", compact, StringComparison.Ordinal);
    }

    [Fact]
    public void Empty_typical_basket_is_empty_not_invalid()
    {
        string compact = ToolResultModelProjection.Compact("get_typical_basket", "{}", "[]");
        Assert.Contains("\"status\":\"empty\"", compact, StringComparison.Ordinal);
        Assert.DoesNotContain("invalid_result", compact, StringComparison.Ordinal);
    }

    [Fact]
    public void Cart_root_id_becomes_cart_id()
    {
        string raw = JsonSerializer.Serialize(new { id = Id, items = new[] { new { productId = Id, quantity = 1 } }, payableMinorUnits = 300 });
        string compact = ToolResultModelProjection.Compact("get_cart", "{}", raw);
        Assert.Contains(Id.ToString(), compact, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("cartId", compact, StringComparison.Ordinal);
        Assert.Contains("payableMinorUnits", compact, StringComparison.Ordinal);
    }

    [Fact]
    public void Wallet_projection_keeps_each_balance_and_does_not_invent_zero()
    {
        string raw = JsonSerializer.Serialize(new
        {
            success = true,
            wallet = new { balanceMinorUnits = 59 },
            credit = new { detail = "Finance.Unavailable" }
        });
        string compact = ToolResultModelProjection.Compact("get_wallet_and_credit", "{}", raw);
        Assert.Contains("59", compact, StringComparison.Ordinal);
        Assert.Contains("unavailable", compact, StringComparison.Ordinal);
        Assert.DoesNotContain("\"availableMinorUnits\":0", compact, StringComparison.Ordinal);
    }

    [Fact]
    public void Personalized_offer_keeps_nested_product_and_quantity()
    {
        string raw = JsonSerializer.Serialize(new
        {
            items = new[]
            {
                new { id = Id, product = new { id = Id, name = "oil" }, suggestedQuantity = 12, approvalStatus = "Approved", amount = 123 }
            }
        });
        string compact = ToolResultModelProjection.Compact("list_personalized_offers", "{}", raw);
        Assert.Contains("productId", compact, StringComparison.Ordinal);
        Assert.Contains("suggestedQuantity", compact, StringComparison.Ordinal);
        Assert.Contains("oil", compact, StringComparison.Ordinal);
    }

    [Fact]
    public void Recent_orders_keep_amount_and_date()
    {
        string raw = JsonSerializer.Serialize(new
        {
            items = new[] { new { id = Id, status = "Delivered", totalAmount = 4000, createdAtUtc = "2026-01-01" } }
        });
        string compact = ToolResultModelProjection.Compact("get_recent_orders", "{}", raw);
        Assert.Contains("4000", compact, StringComparison.Ordinal);
        Assert.Contains("2026-01-01", compact, StringComparison.Ordinal);
        Assert.Contains("orderId", compact, StringComparison.Ordinal);
    }

    [Fact]
    public void Empty_reject_body_is_a_confirmed_rejection()
    {
        string compact = ToolResultModelProjection.Compact(
            "reject_personalized_offer",
            $$"""{"offer_id":"{{Id}}"}""",
            "{}");
        Assert.Contains("rejected", compact, StringComparison.Ordinal);
        Assert.Contains(Id.ToString(), compact, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Large_price_result_keeps_product_rows()
    {
        var items = Enumerable.Range(1, 24).Select(_ => new
        {
            productId = Id,
            name = new string('x', 240),
            title = new string('a', 240),
            price = 1200,
            reason = "price-check"
        });
        string raw = JsonSerializer.Serialize(new { success = true, items });
        string compact = ToolResultModelProjection.Compact("get_product_prices", "{}", raw);
        Assert.Contains("productId", compact, StringComparison.Ordinal);
        Assert.Contains("1200", compact, StringComparison.Ordinal);
        Assert.DoesNotContain("result exceeded model context projection limit", compact, StringComparison.Ordinal);
    }

    [Fact]
    public void Incoming_stock_drops_quantity_and_keeps_expected_date()
    {
        string raw = JsonSerializer.Serialize(new { items = new[] { new { productId = Id, quantity = 99, expectedAtUtc = "2026-12-31" } } });
        string redacted = AssistantStockPrivacy.Redact("list_incoming_stock", raw);
        string compact = ToolResultModelProjection.Compact("list_incoming_stock", "{}", redacted);
        Assert.Contains("2026-12-31", compact, StringComparison.Ordinal);
        Assert.DoesNotContain("99", compact, StringComparison.Ordinal);
    }

    [Fact]
    public void Policy_array_is_accepted()
    {
        string raw = JsonSerializer.Serialize(new[] { new { id = Id, name = "policy", isActive = true } });
        string compact = ToolResultModelProjection.Compact("get_sales_policy_summary", "{}", raw);
        Assert.Contains("policy", compact, StringComparison.Ordinal);
        Assert.DoesNotContain("invalid_result", compact, StringComparison.Ordinal);
    }

    [Fact]
    public void Visit_plan_keeps_date_store_and_sequence()
    {
        string raw = JsonSerializer.Serialize(new
        {
            visits = new[] { new { id = Id, visitDate = "2026-01-01", storeName = "shop", sequence = 2, status = "pending" } }
        });
        string compact = ToolResultModelProjection.Compact("get_visit_plan", "{}", raw);
        Assert.Contains("2026-01-01", compact, StringComparison.Ordinal);
        Assert.Contains("shop", compact, StringComparison.Ordinal);
        Assert.Contains("\"sequence\":2", compact, StringComparison.Ordinal);
    }

    [Fact]
    public void Credit_terms_keep_available_balance_and_omit_missing_deadline()
    {
        string raw = JsonSerializer.Serialize(new
        {
            id = Id,
            limitMinorUnits = 900,
            committedMinorUnits = 100,
            reservedMinorUnits = 0,
            availableMinorUnits = 800
        });
        string compact = ToolResultModelProjection.Compact("get_credit_terms", "{}", raw);
        Assert.Contains("800", compact, StringComparison.Ordinal);
        Assert.DoesNotContain("deadline", compact, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Nested_secret_is_not_projected()
    {
        string compact = ToolResultModelProjection.Compact(
            "get_cart",
            "{}",
            """{"id":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","items":[{"productId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","quantity":1,"token":"secret-token"}]}""");
        Assert.DoesNotContain("secret-token", compact, StringComparison.Ordinal);
    }

    [Fact]
    public void Keyword_inside_an_unrelated_result_is_not_price_evidence()
    {
        OrderPro.Modules.Assistant.Application.Abstractions.Safety.ClaimEvidence evidence = AssistantClaimEvidence.Accumulate(
            new OrderPro.Modules.Assistant.Application.Abstractions.Safety.ClaimEvidence(false, false, false, false, false),
            new OrderPro.Modules.Assistant.Application.Abstractions.Tools.AssistantToolResult(
                "get_sales_policy_summary",
                "{}",
                """{"success":true,"message":"price stock offer"}""",
                false,
                true));
        Assert.False(evidence.HasPriceEvidence);
        Assert.False(evidence.HasStockEvidence);
        Assert.False(evidence.HasOfferEvidence);
    }

    [Fact]
    public void Missing_discount_amount_is_not_serialized_as_zero()
    {
        string summarized = AssistantDiscountSuggestionSummary.Summarize(
            """{"status":"available","suggestions":[{"suggestionId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","actions":[]}]}""");
        Assert.DoesNotContain("\"additionalPayableMinorUnits\":0", summarized, StringComparison.Ordinal);
    }

    private static string SuccessPayload(string tool) => tool switch
    {
        "get_typical_basket" or "get_cart_discount_hints" or "get_sales_policy_summary" =>
            JsonSerializer.Serialize(new[] { new { productId = Id, quantity = 1, name = "policy", isActive = true, title = "hint" } }),
        "get_cart" => JsonSerializer.Serialize(new { id = Id, payableMinorUnits = 300, items = new[] { new { productId = Id, quantity = 1 } } }),
        "get_wallet_and_credit" => """{"success":true,"wallet":{"balanceMinorUnits":59},"credit":{"availableMinorUnits":20}}""",
        "get_credit_terms" => """{"availableMinorUnits":800,"limitMinorUnits":900}""",
        "reject_personalized_offer" or "apply_personalized_offer" or "complete_scheduled_visit" => "{}",
        "get_cart_discount_suggestions" => """{"status":"available","suggestions":[{"suggestionId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","additionalPayableMinorUnits":1500,"actions":[{"productId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","targetQuantity":12}]}]}""",
        "list_incoming_stock" => JsonSerializer.Serialize(new { items = new[] { new { productId = Id, expectedAtUtc = "2026-12-31" } } }),
        "get_visit_plan" => JsonSerializer.Serialize(new { visits = new[] { new { id = Id, visitDate = "2026-01-01", storeName = "shop", sequence = 1, status = "pending" } } }),
        "get_scheduled_visit" => JsonSerializer.Serialize(new { items = new[] { new { id = Id, status = "active", draftLinesJson = "[]" } } }),
        "get_recent_orders" => JsonSerializer.Serialize(new { items = new[] { new { id = Id, status = "Delivered", totalAmount = 4000, createdAtUtc = "2026-01-01" } } }),
        "get_neighbourhood_basket" => JsonSerializer.Serialize(new { sampleSufficient = true, items = new[] { new { productId = Id, quantity = 12, seenIn = 3 } } }),
        "schedule_visit_followup" => """{"success":true,"template":"visit_completed","sent":true,"scheduled":false}""",
        "propose_customer_memory" => """{"success":true,"memoryId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","status":"Proposed"}""",
        _ => JsonSerializer.Serialize(new
        {
            success = true,
            status = "ok",
            cartId = Id,
            items = new[] { new { productId = Id, name = "کالا", quantity = 1, price = 1000, orderabilityStatus = "orderable_for_requested_quantity" } }
        })
    };
}
