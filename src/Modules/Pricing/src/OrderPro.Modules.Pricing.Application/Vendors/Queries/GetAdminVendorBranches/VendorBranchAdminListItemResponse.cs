namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendorBranches;

public sealed record VendorBranchAdminVendorRef(Guid Id, string Name);

public sealed record VendorBranchAdminListItemResponse(
    Guid Id,
    VendorBranchAdminVendorRef Vendor,
    string Name,
    string Code,
    bool IsActive,
    string RowVersion);
