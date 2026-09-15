using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.ArchiveProduct;

public sealed record ArchiveProductCommand(
    Guid Id,
    string RowVersion,
    string IdempotencyKey) : ICommand;
