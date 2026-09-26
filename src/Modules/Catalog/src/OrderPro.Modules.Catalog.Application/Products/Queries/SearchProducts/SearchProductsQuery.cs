using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.SearchProducts;

public sealed record SearchProductsQuery(
    string Term,
    int Limit = 20) : IQuery<IReadOnlyList<SearchProductResponse>>;
