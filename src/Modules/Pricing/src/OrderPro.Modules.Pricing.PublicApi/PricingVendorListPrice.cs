namespace OrderPro.Modules.Pricing.PublicApi;

public sealed record PricingVendorListPriceItem(Guid ProductId, int Quantity);

public sealed record PricingVendorListPrice(
    Guid ProductId,
    decimal Price,
    Guid VendorId,
    Guid VendorBranchId = default,
    Guid VendorProductId = default,
    Guid PriceId = default,
    DateTime ValidFromUtc = default,
    DateTime? ValidUntilUtc = null);
