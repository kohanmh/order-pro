using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Homepage.Commands.ArchiveHomepageSection;

public sealed record ArchiveHomepageSectionCommand(
    Guid Id,
    string RowVersion,
    string IdempotencyKey) : ICommand;
