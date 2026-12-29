namespace OrderPro.Modules.Pricing.PublicApi;

public sealed record PricingSupplyPair(Guid ProductId, Guid VendorBranchId, Guid VendorId);
