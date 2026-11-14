namespace OrderPro.Modules.Pricing.PublicApi;

public sealed record ImportPricingVendorProductsResponse(
    IReadOnlyList<ImportPricingVendorProductItemResult> Results);

public sealed record ImportPricingVendorProductItemResult(
    Guid Id,
    bool Succeeded,
    string? ErrorCode = null);
