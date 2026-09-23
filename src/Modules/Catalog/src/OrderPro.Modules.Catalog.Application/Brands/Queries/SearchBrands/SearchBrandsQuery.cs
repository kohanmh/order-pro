using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Brands.Queries.SearchBrands;

public sealed record SearchBrandsQuery(
    string Term,
    int Limit = 20) : IQuery<IReadOnlyList<SearchBrandResponse>>;
