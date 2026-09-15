using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Commands.UpdateProductImage;

public sealed record UpdateProductImageCommand(
    Guid ProductId,
    Guid Id,
    string ImagePath,
    bool IsPrimary,
    int SortOrder,
    string RowVersion,
    string IdempotencyKey,
    string? AltText = null) : ICommand;
