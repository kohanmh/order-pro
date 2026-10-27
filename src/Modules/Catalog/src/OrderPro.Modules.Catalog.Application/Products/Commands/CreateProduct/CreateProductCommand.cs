using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.CreateProduct;

public sealed record CreateProductCommand(
    string Name,
    string Slug,
    string Sku,
    string Unit,
    int MinOrderQuantity,
    int MaxOrderQuantity,
    int PackSize,
    int PiecesPerCarton,
    decimal Price,
    decimal ConsumerPrice,
    string IdempotencyKey,
    string? Barcode = null,
    Guid? BrandId = null,
    Guid? TaxRateId = null,
    string? Description = null,
    bool IsActive = true,
    bool IsFeatured = false,
    int SortOrder = 0,
    string? OutsourceId = null,
    IReadOnlyList<Guid>? CategoryIds = null,
    IReadOnlyList<Guid>? CustomerCategoryIds = null,
    IReadOnlyList<Guid>? StoreCategoryIds = null,
    IReadOnlyList<CreateProductImageItem>? Images = null) : ICommand<Guid>;

public sealed record CreateProductImageItem(
    string ImagePath,
    string? AltText = null,
    bool IsPrimary = false,
    int Priority = 0);
