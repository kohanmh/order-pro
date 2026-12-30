namespace OrderPro.Modules.Pricing.PublicApi;

public sealed record PricingCoverageMatch(Guid VendorId, string VendorName, int CandidateCount, Guid? BranchId, string? BranchName);
