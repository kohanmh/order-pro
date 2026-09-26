using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAllVendorBranches;

public sealed record GetAllVendorBranchesQuery()
    : IQuery<IReadOnlyList<VendorBranchLookupResponse>>;
