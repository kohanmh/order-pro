namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.LookupVendorBranches;

public sealed record LookupVendorBranchesQuery(IReadOnlyCollection<Guid> Ids)
    : IQuery<IReadOnlyList<VendorBranchLookupResponse>>;
