using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.SearchVendorBranches;

public sealed record SearchVendorBranchesQuery(
    string? Search,
    bool All,
    int Limit,
    string? Cursor,
    Guid UserId,
    Guid? VendorId = null) : IQuery<SearchVendorBranchesResponse>;
