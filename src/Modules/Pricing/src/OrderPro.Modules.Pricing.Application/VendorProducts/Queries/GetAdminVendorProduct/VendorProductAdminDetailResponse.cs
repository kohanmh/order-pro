namespace OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetAdminVendorProduct;

public sealed record VendorProductDetailNamedRef(Guid Id, string Name);

public sealed record VendorProductAdminResponse(
    Guid Id,
    VendorProductDetailNamedRef VendorBranch,
    VendorProductDetailNamedRef Product,
    string? VendorSku,
    int? MinimumQuantity,
    bool IsActive,
    string RowVersion,
    VendorProductDetailNamedRef? Vendor);
