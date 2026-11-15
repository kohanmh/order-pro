using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Homepage.Commands.DeleteHomepageSection;

public sealed record DeleteHomepageSectionCommand(
    Guid Id,
    string RowVersion,
    string IdempotencyKey) : ICommand;
