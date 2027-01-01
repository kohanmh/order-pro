namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.ResolveActiveSupplyPairs;

public sealed record SupplyPairRequest(Guid ProductId, Guid VendorBranchId, Guid VendorId);
