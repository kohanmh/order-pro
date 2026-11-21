namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendorBranches;

public sealed record VendorBranchAdminListItemResponse(
    Guid Id,
    VendorBranchAdminNamedRef Vendor,
    string Name,
    string Code,
    bool IsActive,
    string RowVersion);
