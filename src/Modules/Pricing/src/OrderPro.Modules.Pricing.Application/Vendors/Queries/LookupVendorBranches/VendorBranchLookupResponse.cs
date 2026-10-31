namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.LookupVendorBranches;

public sealed record VendorBranchLookupResponse(
    Guid Id,
    string Name,
    Guid VendorId,
    string VendorName,
    bool IsActive);
