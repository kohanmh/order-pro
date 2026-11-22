namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetAdminVendorBranches;

public sealed record VendorBranchItemResponse(
    Guid Id,
    VendorRef Vendor,
    string Name,
    string Code,
    bool IsActive,
    string RowVersion);

public sealed record VendorRef(Guid Id, string Name);