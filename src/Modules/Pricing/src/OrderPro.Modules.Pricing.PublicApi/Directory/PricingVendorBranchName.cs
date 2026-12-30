namespace OrderPro.Modules.Pricing.PublicApi;

public sealed record PricingVendorBranchName(Guid VendorId, string VendorName, Guid BranchId, string BranchName);
