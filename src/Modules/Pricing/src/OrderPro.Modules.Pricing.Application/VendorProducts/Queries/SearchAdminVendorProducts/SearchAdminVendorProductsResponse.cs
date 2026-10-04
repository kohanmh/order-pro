namespace OrderPro.Modules.Pricing.Application.VendorProducts.Queries.SearchAdminVendorProducts;

public sealed record SearchAdminVendorProductsResponse(
    IReadOnlyList<SearchAdminVendorProductResponse> Items,
    string? NextCursor,
    bool HasNextPage);

public sealed record SearchAdminVendorProductResponse(
    Guid Id,
    Guid ProductId,
    string ProductName,
    string? VendorSku);
