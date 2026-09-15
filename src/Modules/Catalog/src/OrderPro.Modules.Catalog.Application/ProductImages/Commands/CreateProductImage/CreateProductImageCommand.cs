using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Commands.CreateProductImage;

public sealed record CreateProductImageCommand(
    Guid ProductId,
    string ImagePath,
    bool IsPrimary,
    int SortOrder,
    string IdempotencyKey,
    string? AltText = null) : ICommand<Guid>;
