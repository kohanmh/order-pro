using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Commands.Approve;

public sealed record ApproveContentDraftCommand(Guid Id, Guid ApproverId) : ICommand;
