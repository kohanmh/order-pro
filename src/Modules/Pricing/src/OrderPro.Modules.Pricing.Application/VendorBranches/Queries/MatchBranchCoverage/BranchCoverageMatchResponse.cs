namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.MatchBranchCoverage;

public sealed record BranchCoverageMatchResponse(Guid VendorId, string VendorName, int CandidateCount, Guid? BranchId, string? BranchName);
