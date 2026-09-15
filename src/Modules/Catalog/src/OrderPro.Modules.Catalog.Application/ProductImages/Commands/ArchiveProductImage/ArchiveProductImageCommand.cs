using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Commands.ArchiveProductImage;

public sealed record ArchiveProductImageCommand(
    Guid Id,
    string RowVersion,
    string IdempotencyKey) : ICommand;
