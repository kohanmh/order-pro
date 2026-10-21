using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Commands.Delete;

public sealed record DeleteContentDraftCommand(Guid Id) : ICommand;
