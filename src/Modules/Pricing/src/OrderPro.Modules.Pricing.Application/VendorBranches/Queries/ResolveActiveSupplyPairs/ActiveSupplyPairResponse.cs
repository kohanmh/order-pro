namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.ResolveActiveSupplyPairs;

public sealed record ActiveSupplyPairResponse(
    Guid ProductId,
    Guid VendorId,
    Guid VendorBranchId,
    Guid VendorProductId,
    int? MinimumQuantity,
    string Status);
