namespace OrderPro.Modules.Catalog.Application.Products.Queries.SearchProducts;

public sealed record SearchProductsQuery(
    string? Search,
    bool All,
    int Limit,
    string? Cursor,
    Guid UserId,
    IReadOnlySet<Guid>? VisitorProductIds = null,
    Guid? VendorId = null,
    Guid? BrandId = null,
    Guid? CategoryId = null) : IQuery<SearchProductsResponse>;
