using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.UnitTests.Turns;

public sealed class ProductSearchReplyTests
{
    [Fact]
    public void Available_product_states_price_and_stock()
    {
        string reply = ProductSearchReply.Compose(
            """{"success":true,"items":[{"name":"روغن","price":1300000,"inStock":true}]}""");

        Assert.Contains("روغن", reply, StringComparison.Ordinal);
        Assert.Contains("1300000", reply, StringComparison.Ordinal);
        Assert.Contains("موجودی: موجود است", reply, StringComparison.Ordinal);
        Assert.DoesNotContain("موجودی ندارد", reply, StringComparison.Ordinal);
        Assert.DoesNotContain("undefined", reply, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("NaN", reply, StringComparison.Ordinal);
    }

    [Fact]
    public void Missing_product_is_called_unavailable()
    {
        string reply = ProductSearchReply.Compose("""{"success":true,"items":[]}""");

        Assert.Contains("ناموجود", reply, StringComparison.Ordinal);
        Assert.DoesNotContain("undefined", reply, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Inactive_product_is_stated()
    {
        string reply = ProductSearchReply.Compose(
            """{"success":true,"items":[{"name":"روغن","price":1000,"inStock":true,"isActive":false}]}""");

        Assert.Contains("غیرفعال", reply, StringComparison.Ordinal);
        Assert.Contains("1000", reply, StringComparison.Ordinal);
    }

    [Fact]
    public void Product_without_price_does_not_invent_one()
    {
        string reply = ProductSearchReply.Compose(
            """{"success":true,"items":[{"name":"روغن","price":null,"inStock":true}]}""");

        Assert.Contains("قیمت ثبت نشده است", reply, StringComparison.Ordinal);
        Assert.DoesNotContain("1300000", reply, StringComparison.Ordinal);
    }

    [Fact]
    public void Product_without_stock_is_stated()
    {
        string reply = ProductSearchReply.Compose(
            """{"success":true,"items":[{"name":"روغن","price":1000,"inStock":false}]}""");

        Assert.Contains("موجودی ندارد", reply, StringComparison.Ordinal);
    }

    [Fact]
    public void Barcode_from_the_tool_is_shown()
    {
        string reply = ProductSearchReply.Compose(
            """{"success":true,"items":[{"name":"روغن","price":1000,"inStock":true,"barcode":"6260000000011"}]}""");

        Assert.Contains("6260000000011", reply, StringComparison.Ordinal);
    }

    [Fact]
    public void Similar_products_are_all_named()
    {
        string reply = ProductSearchReply.Compose(
            """
            {"success":true,"items":[
              {"name":"روغن الف","price":1000,"inStock":true},
              {"name":"روغن ب","price":2000,"inStock":true}
            ]}
            """);

        Assert.Contains("چند محصول مشابه", reply, StringComparison.Ordinal);
        Assert.Contains("روغن الف", reply, StringComparison.Ordinal);
        Assert.Contains("روغن ب", reply, StringComparison.Ordinal);
        Assert.Contains("1000", reply, StringComparison.Ordinal);
        Assert.Contains("2000", reply, StringComparison.Ordinal);
    }

    [Fact]
    public void Vendor_price_discount_and_tax_come_from_the_tool()
    {
        string reply = ProductSearchReply.Compose(
            """
            {"success":true,"items":[{
              "name":"روغن",
              "price":1170000,
              "vendorPrice":1300000,
              "discountPercent":10,
              "taxPercent":7,
              "inStock":true
            }]}
            """);

        Assert.Contains("1170000", reply, StringComparison.Ordinal);
        Assert.Contains("قیمت تامین کننده 1300000", reply, StringComparison.Ordinal);
        Assert.Contains("تخفیف 10", reply, StringComparison.Ordinal);
        Assert.Contains("مالیات 7", reply, StringComparison.Ordinal);
    }

    [Fact]
    public void Price_after_a_change_replaces_the_previous_amount()
    {
        string before = ProductSearchReply.Compose(
            """{"success":true,"items":[{"name":"روغن","price":1300000,"inStock":true}]}""");
        string after = ProductSearchReply.Compose(
            """{"success":true,"items":[{"name":"روغن","price":1400000,"inStock":true}]}""");

        Assert.Contains("1300000", before, StringComparison.Ordinal);
        Assert.DoesNotContain("1400000", before, StringComparison.Ordinal);
        Assert.Contains("1400000", after, StringComparison.Ordinal);
        Assert.DoesNotContain("1300000", after, StringComparison.Ordinal);
    }

    [Fact]
    public void Unsafe_tool_text_is_not_copied()
    {
        string reply = ProductSearchReply.Compose(
            """{"success":true,"items":[{"name":"undefined","price":null,"inStock":true}]}""");

        Assert.DoesNotContain("undefined", reply, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("NaN", reply, StringComparison.Ordinal);
    }
}
