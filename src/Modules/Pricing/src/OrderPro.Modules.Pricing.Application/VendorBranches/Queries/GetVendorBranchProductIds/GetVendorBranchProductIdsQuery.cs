namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetVendorBranchProductIds;

public sealed record GetVendorBranchProductIdsQuery(
    Guid VendorBranchId) : IQuery<IReadOnlyList<Guid>>;
