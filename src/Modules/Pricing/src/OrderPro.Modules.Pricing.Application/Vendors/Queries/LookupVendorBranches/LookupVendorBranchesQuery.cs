using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.LookupVendorBranches;

public sealed record LookupVendorBranchesQuery(IReadOnlyCollection<Guid> Ids)
    : IQuery<IReadOnlyList<VendorBranchLookupResponse>>;
