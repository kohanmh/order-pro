namespace OrderPro.Modules.Catalog.Application.ProductImages.Queries.GetAdminProductImages;

public sealed record ProductImageAdminResponse(
    Guid Id,
    Guid ProductId,
    string ImagePath,
    string AltText,
    bool IsPrimary,
    int SortOrder,
    string RowVersion,
    string ProductName,
    string ProductSku);
