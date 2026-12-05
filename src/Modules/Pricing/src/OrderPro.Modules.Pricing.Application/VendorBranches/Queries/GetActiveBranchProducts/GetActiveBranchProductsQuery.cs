namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetActiveBranchProducts;

public sealed record GetActiveBranchProductsQuery(
    IReadOnlyList<Guid> VendorBranchIds,
    IReadOnlyList<Guid>? ProductIds = null,
    Guid? VendorProductId = null)
    : IQuery<IReadOnlyList<ActiveBranchProductResponse>>;
