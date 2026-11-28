namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetActiveBranchProducts;

public sealed record ActiveBranchProductResponse(
    Guid VendorId,
    Guid VendorBranchId,
    Guid ProductId,
    Guid VendorProductId,
    int? MinimumQuantity);
