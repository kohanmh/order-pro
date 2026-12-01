namespace OrderPro.Modules.Pricing.PublicApi;

public sealed record PricingVendorBranchLookup(
    Guid Id,
    string Name,
    string Code,
    Guid VendorId,
    string VendorName,
    bool IsActive);
