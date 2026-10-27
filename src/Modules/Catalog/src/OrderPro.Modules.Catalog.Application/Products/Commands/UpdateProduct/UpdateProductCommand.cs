using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.UpdateProduct;

public sealed record UpdateProductCommand(
    Guid Id,
    string Name,
    string Sku,
    string Slug,
    string Unit,
    int MinOrderQuantity,
    int MaxOrderQuantity,
    int PackSize,
    int PiecesPerCarton,
    decimal Price,
    decimal ConsumerPrice,
    bool IsActive,
    bool IsFeatured,
    int SortOrder,
    string RowVersion,
    string IdempotencyKey,
    string? Barcode = null,
    Guid? BrandId = null,
    Guid? TaxRateId = null,
    string? Description = null,
    string? OutsourceId = null,
    IReadOnlyList<Guid>? CategoryIds = null,
    IReadOnlyList<Guid>? CustomerCategoryIds = null,
    IReadOnlyList<Guid>? StoreCategoryIds = null,
    IReadOnlyList<UpdateProductImageItem>? Images = null) : ICommand;

public sealed record UpdateProductImageItem(
    Guid? Id,
    string ImagePath,
    string? AltText = null,
    bool IsPrimary = false,
    int Priority = 0);
