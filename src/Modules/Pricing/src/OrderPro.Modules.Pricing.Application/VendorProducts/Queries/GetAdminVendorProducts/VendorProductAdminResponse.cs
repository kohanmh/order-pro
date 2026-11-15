namespace OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetAdminVendorProducts;

public sealed record VendorProductNamedRef(Guid Id, string Name);

public sealed record VendorProductAdminResponse(
    Guid Id,
    VendorProductNamedRef VendorBranch,
    VendorProductNamedRef Product,
    string? VendorSku,
    int? MinimumQuantity,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    string RowVersion,
    VendorProductNamedRef? Vendor);
