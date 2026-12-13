namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetBranchCoverage;

public sealed record GetBranchCoverageQuery(Guid BranchId) : IQuery<IReadOnlyList<BranchCoverageResponse>>;
