using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class StoreProductVendorFilterTests
{
    [Fact]
    public void Catalog_preview_marks_the_product_out_of_stock_without_creating_an_offer()
    {
        var vendorId = Guid.NewGuid();
        ProductCardResponse preview = CatalogVendorPreview.Card(new ProductCardResponse { Price = 100m }, vendorId);

        Assert.Equal(vendorId, preview.VendorId);
        Assert.Equal(100m, preview.Price);
        Assert.False(preview.InStock);
        Assert.Null(preview.VendorBranchId);
        Assert.Null(preview.VendorProductId);
    }

    [Fact]
    public void Catalog_preview_does_not_expand_a_visitor_scope_or_an_unfiltered_list()
    {
        Assert.True(CatalogVendorPreview.CanShow(1, null, null));
        Assert.False(CatalogVendorPreview.CanShow(0, null, null));
        Assert.False(CatalogVendorPreview.CanShow(1, Guid.NewGuid(), null));
        Assert.False(CatalogVendorPreview.CanShow(1, null, new HashSet<Guid>()));
    }

    [Fact]
    public void Vendor_filter_keeps_only_active_offers_from_selected_store_branches()
    {
        var selectedVendorId = Guid.NewGuid();
        var otherVendorId = Guid.NewGuid();
        var unavailableVendorId = Guid.NewGuid();
        var selectedBranchId = Guid.NewGuid();
        var otherBranchId = Guid.NewGuid();
        var sharedProductId = Guid.NewGuid();
        var otherProductId = Guid.NewGuid();
        StoreProductOffer selectedOffer = new(selectedVendorId, selectedBranchId, sharedProductId, Guid.NewGuid(), null);
        StoreProductScope scope = new(
            [sharedProductId, otherProductId],
            [new(selectedBranchId, [sharedProductId]), new(otherBranchId, [sharedProductId, otherProductId])],
            [
                selectedOffer,
                new(otherVendorId, otherBranchId, sharedProductId, Guid.NewGuid(), null),
                new(otherVendorId, otherBranchId, otherProductId, Guid.NewGuid(), null)
            ]);

        StoreProductScope filtered = scope.RestrictToVendors(new HashSet<Guid> { selectedVendorId, unavailableVendorId });

        Assert.Equal(sharedProductId, Assert.Single(filtered.ProductIds));
        Assert.Equal(selectedBranchId, Assert.Single(filtered.Branches).VendorBranchId);
        Assert.Equal(selectedOffer, Assert.Single(filtered.Offers));
        Assert.Empty(scope.RestrictToVendors(new HashSet<Guid> { unavailableVendorId }).ProductIds);
    }
}
