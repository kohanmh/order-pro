using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Commands.CreateGlobalProductImage;

public sealed record CreateGlobalProductImageCommand(
    Guid ProductId,
    string ImagePath,
    bool IsPrimary,
    int SortOrder,
    string IdempotencyKey,
    string? AltText = null) : ICommand<Guid>;
