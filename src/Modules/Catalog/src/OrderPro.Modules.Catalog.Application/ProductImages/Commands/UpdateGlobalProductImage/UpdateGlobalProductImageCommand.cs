using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Commands.UpdateGlobalProductImage;

public sealed record UpdateGlobalProductImageCommand(
    Guid Id,
    Guid ProductId,
    string ImagePath,
    bool IsPrimary,
    int SortOrder,
    string RowVersion,
    string IdempotencyKey,
    string? AltText = null) : ICommand;
