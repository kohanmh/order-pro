namespace OrderPro.Modules.Pricing.PublicApi;

public sealed record PricingVendorListPriceItem(Guid ProductId, int Quantity);

// Catalog supplies these identities only after resolving the server-side store scope.
public sealed record PricingSelectedVendorOffer(
    Guid ProductId,
    Guid VendorId,
    Guid VendorBranchId,
    Guid VendorProductId,
    int Quantity,
    int? MinimumQuantity);

public sealed record PricingVendorListPrice(
    Guid ProductId,
    decimal Price,
    Guid VendorId,
    Guid VendorBranchId = default,
    Guid VendorProductId = default,
    Guid PriceId = default,
    DateTime ValidFromUtc = default,
    DateTime? ValidUntilUtc = null);
