namespace OrderPro.Modules.Customers.PublicApi;

/// <summary>One store-vendor connection: the vendor's branch assigned to a store.</summary>
public sealed record CustomerOrderableBranch(Guid VendorBranchId, Guid VendorId);
