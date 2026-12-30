using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Pricing.PublicApi;

public sealed record PricingActiveBranchProduct(
    Guid VendorId,
    Guid VendorBranchId,
    Guid ProductId,
    Guid VendorProductId = default,
    int? MinimumQuantity = null);

public sealed record PricingBranchProductIdsLookup(
    bool IsAvailable,
    IReadOnlyList<Guid> ProductIds);

public sealed record PricingProductVendorOwner(Guid ProductId, Guid VendorId);

public sealed record VendorLookup(Guid Id, string Code, string Name, bool IsActive);
