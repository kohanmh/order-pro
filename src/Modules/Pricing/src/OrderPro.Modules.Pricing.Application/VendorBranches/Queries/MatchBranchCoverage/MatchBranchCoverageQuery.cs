namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.MatchBranchCoverage;

public sealed record MatchBranchCoverageQuery(decimal Longitude, decimal Latitude) : IQuery<IReadOnlyList<BranchCoverageMatchResponse>>;
