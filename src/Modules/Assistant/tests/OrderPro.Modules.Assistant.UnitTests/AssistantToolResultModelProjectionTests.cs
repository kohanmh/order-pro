using System.Text.Json;
using OrderPro.Modules.Assistant.Application.Assistant;

namespace OrderPro.Modules.Assistant.UnitTests;

public sealed class AssistantToolResultModelProjectionTests
{
    [Fact]
    public void Cart_result_keeps_requested_and_per_line_outcomes_without_raw_payload()
    {
        string raw = $$"""
        {
          "success": true,
          "cartId": "11111111-1111-1111-1111-111111111111",
          "added": [{"productId":"22222222-2222-2222-2222-222222222222","quantity":12,"name":"قهوه"}],
          "skipped": [
            {"productId":"33333333-3333-3333-3333-333333333333","quantity":2,"reasonCode":"Carts.InsufficientStock","detail":"موجودی کافی نیست"},
            {"productId":"44444444-4444-4444-4444-444444444444","quantity":1,"reasonCode":"Carts.InsufficientStock"}
          ],
          "sensitiveApprovalToken":"do-not-forward"
        }
        """;

        string compact = ToolResultModelProjection.Compact(
            "add_to_cart",
            "{\"product_id\":\"22222222-2222-2222-2222-222222222222\",\"quantity\":12}",
            raw);

        using var document = JsonDocument.Parse(compact);
        JsonElement root = document.RootElement;
        Assert.True(root.GetProperty("success").GetBoolean());
        Assert.Equal(12, root.GetProperty("requested").GetProperty("quantity").GetInt32());
        Assert.Equal(1, root.GetProperty("added").GetArrayLength());
        Assert.Equal(2, root.GetProperty("skipped").GetArrayLength());
        Assert.Equal("Carts.InsufficientStock", root.GetProperty("skipped")[0].GetProperty("reasonCode").GetString());
        Assert.DoesNotContain("sensitiveApprovalToken", compact, StringComparison.Ordinal);
    }

    [Fact]
    public void Large_result_is_bounded_and_never_falls_back_to_raw_json()
    {
        string raw = "{\"success\":true,\"items\":[{\"id\":\"1\",\"name\":\""
            + new string('x', 500)
            + "\"}]}";
        string compact = ToolResultModelProjection.Compact("search_products", "{\"query\":\"قهوه\"}", raw);

        Assert.True(compact.Length < 12000);
        Assert.Contains("truncated", compact, StringComparison.Ordinal);
        Assert.DoesNotContain(new string('x', 500), compact, StringComparison.Ordinal);
    }

    [Fact]
    public void Availability_projection_strips_raw_stock_quantities()
    {
        string raw = """
        {
          "success": true,
          "items": [
            {
              "productId": "22222222-2222-2222-2222-222222222222",
              "name": "روغن",
              "available": 11127,
              "availableQuantity": 11127,
              "orderable": true,
              "orderabilityStatus": "orderable_for_requested_quantity",
              "baseQuantity": 12,
              "requiredQuantity": 12,
              "existingCartQuantity": 3
            }
          ]
        }
        """;

        string compact = ToolResultModelProjection.Compact(
            "check_availability",
            "{\"product_id\":\"22222222-2222-2222-2222-222222222222\",\"quantity\":1,\"unit\":\"carton\"}",
            raw);

        Assert.DoesNotContain("11127", compact, StringComparison.Ordinal);
        Assert.DoesNotContain("availableQuantity", compact, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("inStock", compact, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("orderabilityStatus", compact, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("orderable_for_requested_quantity", compact, StringComparison.Ordinal);
        // Customer cart qty / carton size / requested qty are allowed; branch stock counts are not.
        Assert.Contains("\"baseQuantity\":12", compact, StringComparison.Ordinal);
        Assert.Contains("\"requiredQuantity\":12", compact, StringComparison.Ordinal);
        Assert.Contains("\"existingCartQuantity\":3", compact, StringComparison.Ordinal);
    }

    [Fact]
    public void Volume_gift_projection_keeps_options_and_drops_stock_counts()
    {
        string raw = """
        {
          "requiresVendorBranch": false,
          "volumeGifts": [
            {
              "discountId": "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
              "name": "طرح حجمی",
              "status": "RequireWaiver",
              "tierMinimum": 10,
              "basis": "Carton",
              "availableQuantity": 80,
              "options": [
                {
                  "optionId": "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
                  "availability": "Unavailable",
                  "onHand": 3,
                  "items": [
                    { "productId": "cccccccc-cccc-cccc-cccc-cccccccccccc", "name": "روغن", "quantity": 2, "unit": "عدد" }
                  ]
                }
              ]
            }
          ]
        }
        """;

        string compact = ToolResultModelProjection.Compact("preview_checkout", "{}", raw);

        Assert.Contains("RequireWaiver", compact, StringComparison.Ordinal);
        Assert.Contains("Unavailable", compact, StringComparison.Ordinal);
        Assert.Contains("\"quantity\":2", compact, StringComparison.Ordinal);
        Assert.DoesNotContain("availableQuantity", compact, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onHand", compact, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("80", compact, StringComparison.Ordinal);
    }
}
