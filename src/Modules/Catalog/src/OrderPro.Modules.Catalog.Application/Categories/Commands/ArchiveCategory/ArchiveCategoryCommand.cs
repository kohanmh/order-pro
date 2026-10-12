using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Categories.Commands.ArchiveCategory;

public sealed record ArchiveCategoryCommand(
    Guid Id,
    string RowVersion,
    string IdempotencyKey) : ICommand<ArchiveCategoryResponse>;

public sealed record ArchiveCategoryResponse(int ArchivedCount);
