namespace OrderPro.Modules.Catalog.Application.Brands.Queries.SearchBrands;

public sealed record SearchBrandsResponse(
    IReadOnlyList<SearchBrandResponse> Items,
    string? NextCursor,
    bool HasNextPage);

public sealed record SearchBrandResponse(
    Guid Id,
    string Name,
    string Slug);
