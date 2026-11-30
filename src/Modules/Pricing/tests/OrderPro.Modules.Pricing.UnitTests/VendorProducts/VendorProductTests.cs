
using OrderPro.Modules.Pricing.Domain.VendorProducts;
namespace OrderPro.Modules.Pricing.UnitTests.VendorProducts;

public sealed class VendorProductTests
{
    [Fact]
    public void Offer_requires_the_catalog_product_owner_to_match_the_branch_vendor()
    {
        var vendorId = Guid.NewGuid();

        Assert.True(VendorProductOwnership.Ensure(vendorId, vendorId).IsSuccess);
        Assert.Equal(VendorProductErrors.ProductVendorMismatch,
            VendorProductOwnership.Ensure(Guid.NewGuid(), vendorId).Error);
        Assert.Equal(VendorProductErrors.ProductVendorMismatch,
            VendorProductOwnership.Ensure(null, vendorId).Error);
    }

    [Fact]
    public void Create_requires_identifiers_and_positive_minimum()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Assert.True(VendorProduct.Create(Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), "sku", 1, true, now).IsFailure);
        Assert.True(VendorProduct.Create(Guid.NewGuid(), Guid.Empty, Guid.NewGuid(), "sku", 1, true, now).IsFailure);
        Assert.True(VendorProduct.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "sku", 0, true, now).IsFailure);
        Assert.True(VendorProduct.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "sku", null, true, now).IsSuccess);
        Assert.True(VendorProduct.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), " sku ", 2, true, now).IsSuccess);
    }

    [Fact]
    public void Supplier_minimum_overrides_product_minimum_when_present()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        VendorProduct product = VendorProduct.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            2,
            true,
            now).Value;

        Assert.Equal(2, product.FirstValidOrderQuantity(5, 10, 1).Value);
    }

    [Fact]
    public void Product_minimum_is_used_when_supplier_minimum_is_empty()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        VendorProduct product = VendorProduct.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            null,
            true,
            now).Value;

        Assert.Equal(5, product.FirstValidOrderQuantity(5, 10, 1).Value);
    }

    [Fact]
    public void FirstValidOrderQuantity_aligns_to_pack_inside_product_range()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        VendorProduct product = VendorProduct.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            5,
            true,
            now).Value;

        Assert.Equal(6, product.FirstValidOrderQuantity(2, 12, 3).Value);
        Assert.True(product.FirstValidOrderQuantity(2, 4, 3).IsFailure);
    }

    [Fact]
    public void Configure_persists_branch_and_product_change()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        var vendorId = Guid.NewGuid();
        VendorProduct product = VendorProduct.Create(
            Guid.NewGuid(),
            vendorId,
            Guid.NewGuid(),
            "sku",
            2,
            true,
            now).Value;
        var branchId = Guid.NewGuid();
        var catalogProductId = Guid.NewGuid();

        Assert.True(product.Configure(branchId, vendorId, catalogProductId, "sku-2", 3, true, now.AddMinutes(1)).IsSuccess);
        Assert.Equal(branchId, product.VendorBranchId);
        Assert.Equal(catalogProductId, product.ProductId);
        Assert.Equal("sku-2", product.VendorSku);
        Assert.Equal(3, product.MinimumQuantity);
    }
}
