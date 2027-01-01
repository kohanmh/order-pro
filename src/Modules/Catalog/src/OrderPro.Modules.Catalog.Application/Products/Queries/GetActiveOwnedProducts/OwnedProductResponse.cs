namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetActiveOwnedProducts;

public sealed record OwnedProductResponse(
    Guid Id,
    Guid VendorId,
    int MinOrderQuantity,
    int MaxOrderQuantity,
    int PackSize,
    bool IsActive);
