using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Pricing.PublicApi;

public interface IPricingImportApi
{
    Task<ImportPricingVendorProductsResponse> ImportVendorProductsAsync(
        ImportPricingVendorProductsRequest request,
        CancellationToken cancellationToken = default);

    Task<ImportPricingVendorPricesResponse> ImportVendorPricesAsync(
        ImportPricingVendorPricesRequest request,
        CancellationToken cancellationToken = default);
}