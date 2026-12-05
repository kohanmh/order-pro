namespace OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetAdminVendorProducts;

public sealed record NamedRef(Guid Id, string Name);

public sealed record VendorProductAdminItemResponse(
    Guid Id,
    NamedRef VendorBranch,
    NamedRef Product,
    string? VendorSku,
    int? MinimumQuantity,
    bool IsActive,
    string RowVersion,
    NamedRef? Vendor);
