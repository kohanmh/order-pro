
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.OrderLines;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class StrictVendorPricingCheckoutMigrationTests
{
    [Fact]
    public void CheckoutSnapshotsEffectivePriceCostLegalNamesAndProformaLink()
    {
        DateTime now = DateTime.UtcNow;
        var product = Guid.NewGuid();
        var price = Guid.NewGuid();
        Order order = Order.Create(Guid.NewGuid(), Guid.NewGuid(), now, Guid.NewGuid()).Value;
        order.CaptureCheckoutSnapshot(
            "address",
            "recipient",
            "09120000000",
            "Customer",
            "Store",
            "Vendor",
            "",
            "",
            "",
            "",
            "");
        Assert.True(order.AddQuotedLine(
            product,
            Guid.NewGuid(),
            price,
            10,
            750,
            "IRR",
            now,
            now.AddMinutes(-1),
            now.AddMinutes(5),
            Guid.NewGuid(),
            520,
            "vendor_price",
            $"vendor-price:{price}",
            "Product",
            "SKU",
            "case",
            "Vendor",
            0,
            0,
            0).IsSuccess);
        OrderLine line = Assert.Single(order.Lines);
        Assert.Equal(750, line.UnitPriceMinorUnits);
        Assert.Equal(520, line.UnitCostMinorUnits);
        Assert.Equal("vendor_price", line.PricingSource);
        Assert.Equal($"vendor-price:{price}", line.PricingReference);
        Assert.Equal(("Product", "SKU", "Vendor"), (line.ProductNameSnapshot, line.ProductSkuSnapshot, line.VendorNameSnapshot));
        Assert.Equal(("Customer", "Store", "Vendor"), (order.CustomerNameSnapshot, order.StoreNameSnapshot, order.VendorNameSnapshot));
        Assert.Equal(line.TotalPriceMinorUnits, order.SubtotalMinorUnits);
        Assert.Equal(price, line.PriceId);
        Assert.Equal(product, line.ProductId);
    }
}
