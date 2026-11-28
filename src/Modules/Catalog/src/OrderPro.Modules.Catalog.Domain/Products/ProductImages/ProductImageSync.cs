namespace OrderPro.Modules.Catalog.Domain.Products.ProductImages;

public readonly record struct ProductImageSync(
    Guid? Id,
    string ImagePath,
    string? AltText,
    bool IsPrimary,
    int SortOrder);
