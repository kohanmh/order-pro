namespace OrderPro.Modules.Catalog.Application.Brands.Queries.GetBrands;

public sealed record BrandItemResponse(
    Guid Id,
    string Name,
    string Slug,
    string LatinName,
    string ImagePath,
    bool IsFavourite);
