namespace OrderPro.Modules.Pricing.PublicApi;

public sealed record ImportPricingVendorPricesResponse(
    IReadOnlyList<ImportPricingVendorPriceItemResult> Results);

public sealed record ImportPricingVendorPriceItemResult(
    Guid Id,
    bool Succeeded,
    string? ErrorCode = null);
