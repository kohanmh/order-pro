using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class UnassignedVendorPreviewTests
{
    [Theory]
    [InlineData(null, ProductAccessRequestState.ActivationRequired)]
    [InlineData(VendorBranchAccessRequestStatus.Pending, ProductAccessRequestState.ActivationPending)]
    [InlineData(VendorBranchAccessRequestStatus.Approved, ProductAccessRequestState.ActivationRequired)]
    [InlineData(VendorBranchAccessRequestStatus.Rejected, ProductAccessRequestState.ActivationRequired)]
    [InlineData(VendorBranchAccessRequestStatus.Cancelled, ProductAccessRequestState.ActivationRequired)]
    public void Preview_keeps_catalog_price_and_maps_latest_request_status(
        VendorBranchAccessRequestStatus? status,
        ProductAccessRequestState expectedState)
    {
        var vendorId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        ProductCardResponse[] cards =
        [
            new() { Id = productId, Price = 100m, CatalogPrice = 100m, FinalPrice = 100m }
        ];
        GetProductsItemResponse response = Assert.Single(GetProductsQueryHandler.ToPreviewPage(
            cards, vendorId, page: 1, pageSize: 10, totalCount: 1, latestRequestStatus: status).Items);

        Assert.Equal(productId, response.Id);
        Assert.Equal(vendorId, response.VendorId);
        Assert.Equal(100m, response.Price);
        Assert.Equal(StorefrontPriceSources.CatalogBasePrice, response.PriceSource);
        Assert.Equal(expectedState, response.AccessRequestState);
        Assert.Null(response.VendorBranchId);
        Assert.Null(response.VendorProductId);
        Assert.Null(response.InStock);
        Assert.Null(response.PriceId);
    }
}
