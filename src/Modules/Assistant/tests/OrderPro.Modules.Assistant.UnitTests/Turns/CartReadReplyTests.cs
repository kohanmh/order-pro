using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.UnitTests.Turns;

public sealed class CartReadReplyTests
{
    [Fact]
    public void Show_cart_reports_the_real_line_quantity_and_amount()
    {
        const string cart = """
            {
              "subtotalMinorUnits": 1170000,
              "totalMinorUnits": 1170000,
              "vendorBranches": [
                {
                  "items": [
                    {
                      "quantity": 1,
                      "unitPriceMinorUnits": 1170000,
                      "totalMinorUnits": 1170000,
                      "product": { "name": "روغن مایع" }
                    }
                  ]
                }
              ]
            }
            """;

        string reply = CartReadReply.Compose(cart);

        Assert.Contains("سبد", reply, StringComparison.Ordinal);
        Assert.Contains("روغن مایع", reply, StringComparison.Ordinal);
        Assert.Contains("تعداد 1", reply, StringComparison.Ordinal);
        Assert.Contains("1170000", reply, StringComparison.Ordinal);
        Assert.DoesNotContain("سبد تغییر نکرد", reply, StringComparison.Ordinal);
    }

    [Fact]
    public void Empty_cart_is_stated_explicitly()
    {
        string reply = CartReadReply.Compose("""{"items":[],"subtotalMinorUnits":0,"totalMinorUnits":0,"vendorBranches":[]}""");

        Assert.Contains("سبد خرید خالی است", reply, StringComparison.Ordinal);
        Assert.Contains("صفر", reply, StringComparison.Ordinal);
    }

    [Fact]
    public void Cart_api_error_is_kept_visible()
    {
        string reply = CartReadReply.Compose(
            """{"success":false,"error":"Carts.InventoryForbidden","detail":"دسترسی به موجودی انبار مجاز نیست"}""");

        Assert.Contains("سبد", reply, StringComparison.Ordinal);
        Assert.Contains("Carts.InventoryForbidden", reply, StringComparison.Ordinal);
        Assert.Contains("دسترسی به موجودی انبار مجاز نیست", reply, StringComparison.Ordinal);
        Assert.DoesNotContain("سبد تغییر نکرد", reply, StringComparison.Ordinal);
    }
}
