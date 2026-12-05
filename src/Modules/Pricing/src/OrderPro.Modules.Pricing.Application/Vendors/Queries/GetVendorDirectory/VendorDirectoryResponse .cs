namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.GetVendorDirectory;

public sealed record VendorDirectoryResponse(
    Guid Id,
    string Code,
    string Name,
    bool IsActive);
