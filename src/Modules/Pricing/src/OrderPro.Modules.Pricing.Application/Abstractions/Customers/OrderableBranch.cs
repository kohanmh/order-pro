namespace OrderPro.Modules.Pricing.Application.Abstractions.Customers;

/// <summary>One store-vendor connection: the vendor's branch assigned to a store.</summary>
public sealed record OrderableBranch(Guid VendorBranchId, Guid VendorId);
