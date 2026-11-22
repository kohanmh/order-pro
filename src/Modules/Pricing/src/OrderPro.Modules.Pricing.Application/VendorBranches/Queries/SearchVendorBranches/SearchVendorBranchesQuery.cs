namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.SearchVendorBranches;

public sealed record SearchVendorBranchesQuery(
    string? Search,
    bool All,
    int Limit,
    string? Cursor,
    Guid UserId,
    Guid? VendorId = null) : IQuery<SearchVendorBranchesResponse>;
