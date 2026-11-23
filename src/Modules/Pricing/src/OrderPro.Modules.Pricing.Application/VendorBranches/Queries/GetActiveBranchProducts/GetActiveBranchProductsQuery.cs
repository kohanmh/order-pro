namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetActiveBranchProducts;

public sealed record GetActiveBranchProductsQuery(
    IReadOnlyList<Guid> VendorBranchIds)
    : IQuery<IReadOnlyList<ActiveBranchProductResponse>>;

public sealed record ActiveBranchProductResponse(
    Guid VendorId,
    Guid VendorBranchId,
    Guid ProductId);
