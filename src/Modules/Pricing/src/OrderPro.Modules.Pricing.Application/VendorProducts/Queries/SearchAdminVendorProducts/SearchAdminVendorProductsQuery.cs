using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Queries.SearchAdminVendorProducts;

public sealed record SearchAdminVendorProductsQuery(
    string? Search,
    bool All,
    int Limit,
    string? Cursor,
    Guid UserId,
    Guid? VendorBranchId = null) : IQuery<SearchAdminVendorProductsResponse>;
