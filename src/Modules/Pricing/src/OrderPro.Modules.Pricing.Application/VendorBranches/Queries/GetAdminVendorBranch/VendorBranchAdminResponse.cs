namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetAdminVendorBranch;

public sealed record VendorBranchAdminMethodResponse(Guid Id, string Name);

public sealed record VendorRef(Guid Id, string Name);

public sealed record VendorBranchAdminResponse(
    Guid Id,
    VendorRef Vendor,
    string Name,
    string Code,
    string? Phone,
    string? Address,
    bool IsActive,
    string RowVersion,
    IReadOnlyList<VendorBranchAdminMethodResponse> SupportedPaymentMethods,
    IReadOnlyList<VendorBranchAdminMethodResponse> SupportedDeliveryMethods);
