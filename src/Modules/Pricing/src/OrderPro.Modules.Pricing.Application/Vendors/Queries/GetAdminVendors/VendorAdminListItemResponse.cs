namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendors;

public sealed record VendorAdminListItemResponse(
    Guid Id,
    string Name,
    string Code,
    string? Phone,
    string? EconomicCode,
    string? ImagePath,
    bool IsActive,
    string RowVersion);
