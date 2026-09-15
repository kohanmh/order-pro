using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Brands.Commands.ArchiveBrand;

public sealed record ArchiveBrandCommand(
    Guid Id,
    string RowVersion,
    string IdempotencyKey) : ICommand;
