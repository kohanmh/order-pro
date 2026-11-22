namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.LookupVendorBranches;

public sealed record VendorBranchLookupResponse(
    Guid Id,
    string Name,
    string Code,
    Guid VendorId,
    string VendorName,
    bool IsActive);
