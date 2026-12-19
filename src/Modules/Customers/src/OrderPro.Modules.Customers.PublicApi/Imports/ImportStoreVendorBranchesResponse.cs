namespace OrderPro.Modules.Customers.PublicApi;

public sealed record ImportStoreVendorBranchesResponse(
    IReadOnlyList<ImportCustomersStoreVendorBranchItemResult> Results);

public sealed record ImportCustomersStoreVendorBranchItemResult(
    Guid Id,
    bool Succeeded,
    string? ErrorCode = null);
