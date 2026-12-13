namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetBranchCoverage;

public sealed record BranchCoverageResponse(Guid Id, string Name, string? Draft, string? Published, DateTime? PublishedAtUtc, Guid? PublishedBy);
