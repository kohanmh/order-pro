namespace OrderPro.Modules.Catalog.Application.Brands.Queries.GetBrands;

public sealed record BrandItemResponse(
    Guid Id,
    string Name,
    string Slug,
    string LatinName,
    string ImagePath,
    int Priority,
    bool IsActive,
    bool IsFavourite,
    DateTime CreatedAtUtc,
    string RowVersion);
