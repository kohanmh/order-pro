using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.SearchProducts;

public sealed record SearchProductsQuery(
    string? Search,
    bool All,
    int Limit,
    string? Cursor,
    Guid UserId,
    IReadOnlySet<Guid>? VisitorProductIds = null,
    Guid? VendorId = null) : IQuery<SearchProductsResponse>;
