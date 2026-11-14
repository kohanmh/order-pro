namespace OrderPro.Modules.Pricing.PublicApi;

public interface IPricingApi
{
    Task<ImportPricingVendorProductsResponse> ImportVendorProductsAsync(
        ImportPricingVendorProductsRequest request,
        CancellationToken cancellationToken = default);

    Task<ImportPricingVendorPricesResponse> ImportVendorPricesAsync(
        ImportPricingVendorPricesRequest request,
        CancellationToken cancellationToken = default);
}
