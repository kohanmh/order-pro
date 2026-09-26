namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAllVendorBranches;

public sealed record VendorBranchLookupResponse(
    Guid Id,
    string Name,
    string Code);
