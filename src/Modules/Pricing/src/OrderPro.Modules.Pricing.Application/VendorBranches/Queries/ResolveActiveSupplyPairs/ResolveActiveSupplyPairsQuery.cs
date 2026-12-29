namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.ResolveActiveSupplyPairs;

public sealed record ResolveActiveSupplyPairsQuery(IReadOnlyList<SupplyPairRequest> Pairs)
    : IQuery<IReadOnlyList<ActiveSupplyPairResponse>>;
