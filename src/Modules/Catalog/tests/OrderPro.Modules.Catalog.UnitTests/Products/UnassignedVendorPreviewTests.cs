using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class UnassignedVendorPreviewTests
{
    [Fact]
    public void Preview_selects_a_stable_active_offer_and_omits_products_without_one()
    {
        var vendorId = Guid.NewGuid();
        var otherVendorId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var unavailableProductId = Guid.NewGuid();
        var firstBranchId = Guid.Parse("10000000-0000-0000-0000-000000000001");
        var secondBranchId = Guid.Parse("20000000-0000-0000-0000-000000000001");
        var firstOfferId = Guid.NewGuid();
        ProductCardResponse[] cards =
        [
            new() { Id = productId, Price = 100m, FinalPrice = 100m },
            new() { Id = unavailableProductId }
        ];
        PricingActiveBranchProduct[] offers =
        [
            new(vendorId, secondBranchId, productId, Guid.NewGuid()),
            new(otherVendorId, firstBranchId, unavailableProductId, Guid.NewGuid()),
            new(vendorId, firstBranchId, productId, firstOfferId)
        ];

        IReadOnlyList<ProductCardResponse> selected = GetProductsQueryHandler.AddPreviewOfferIdentity(
            cards, vendorId, offers);
        ProductCardResponse product = Assert.Single(selected);
        var response = GetProductsItemResponse.From(product, isOrderable: false);

        Assert.Equal(productId, response.Id);
        Assert.Equal(vendorId, response.VendorId);
        Assert.Equal(firstBranchId, response.VendorBranchId);
        Assert.Equal(firstOfferId, response.VendorProductId);
        Assert.False(response.IsOrderable);
        Assert.Null(response.InStock);
        Assert.Null(response.PriceId);
    }
}
