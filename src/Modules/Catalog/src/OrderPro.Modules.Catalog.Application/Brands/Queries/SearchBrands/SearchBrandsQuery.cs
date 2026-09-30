using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Brands.Queries.SearchBrands;

public sealed record SearchBrandsQuery(
    string? Search,
    bool All,
    int Limit,
    string? Cursor,
    Guid UserId) : IQuery<SearchBrandsResponse>;
