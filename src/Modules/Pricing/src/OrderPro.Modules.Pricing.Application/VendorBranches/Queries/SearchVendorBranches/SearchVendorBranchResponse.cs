namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.SearchVendorBranches;

public sealed record SearchVendorBranchesResponse(
    IReadOnlyList<SearchVendorBranchResponse> Items,
    string? NextCursor,
    bool HasNextPage);

public sealed record SearchVendorBranchResponse(
    Guid Id,
    Guid VendorId,
    string Name,
    string Code);
