namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.LookupVendors;

public sealed record VendorLookupResponse(
    Guid VendorId,
    string VendorName,
    Guid BranchId,
    string BranchName);