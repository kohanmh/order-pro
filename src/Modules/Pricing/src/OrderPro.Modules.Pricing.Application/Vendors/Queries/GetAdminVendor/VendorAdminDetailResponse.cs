namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendor;

public sealed record VendorAdminDetailResponse(
    Guid Id,
    string Name,
    string Code,
    string? Phone,
    string? Address,
    string? EconomicCode,
    string? ImagePath,
    bool IsActive,
    DateTime CreatedAtUtc,
    string RowVersion);
