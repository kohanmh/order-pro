namespace OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetAdminVendorProducts;

public sealed record VendorProductListNamedRef(Guid Id, string Name);

public sealed record VendorProductAdminItemResponse(
    Guid Id,
    VendorProductListNamedRef VendorBranch,
    VendorProductListNamedRef Product,
    string? VendorSku,
    int? MinimumQuantity,
    bool IsActive,
    string RowVersion,
    VendorProductListNamedRef? Vendor);
