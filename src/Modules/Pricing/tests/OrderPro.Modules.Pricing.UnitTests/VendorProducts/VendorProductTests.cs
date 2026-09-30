using OrderPro.Modules.Pricing.Domain.VendorProducts;

namespace OrderPro.Modules.Pricing.UnitTests.VendorProducts;

public sealed class VendorProductTests
{
    [Fact]
    public void Create_requires_identifiers_and_positive_minimum()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Assert.True(VendorProduct.Create(Guid.Empty, Guid.NewGuid(), "sku", 1, now).IsFailure);
        Assert.True(VendorProduct.Create(Guid.NewGuid(), Guid.NewGuid(), "sku", 0, now).IsFailure);
        Assert.True(VendorProduct.Create(Guid.NewGuid(), Guid.NewGuid(), " sku ", 2, now).IsSuccess);
    }

    [Fact]
    public void FirstValidOrderQuantity_aligns_to_pack_inside_product_range()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        VendorProduct product = VendorProduct.Create(Guid.NewGuid(), Guid.NewGuid(), null, 5, now).Value;

        Assert.Equal(6, product.FirstValidOrderQuantity(2, 12, 3).Value);
        Assert.True(product.FirstValidOrderQuantity(2, 4, 3).IsFailure);
    }
}
