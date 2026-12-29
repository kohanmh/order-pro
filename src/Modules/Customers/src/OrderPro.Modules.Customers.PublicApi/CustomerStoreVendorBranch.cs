namespace OrderPro.Modules.Customers.PublicApi;

/// <summary>Store-to-vendor branch assignment used to build owner-scoped supply pairs.</summary>
public sealed record CustomerStoreVendorBranch(Guid VendorBranchId, Guid VendorId);
