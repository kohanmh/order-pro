namespace OrderPro.Modules.Catalog.Application.Brands.Queries.GetAdminBrands;

public sealed record BrandAdminListItemResponse(
    Guid Id,
    string Name,
    string Slug,
    string LatinName,
    string ImagePath,
    int Priority,
    bool IsActive,
    bool IsFavourite,
    string RowVersion);
