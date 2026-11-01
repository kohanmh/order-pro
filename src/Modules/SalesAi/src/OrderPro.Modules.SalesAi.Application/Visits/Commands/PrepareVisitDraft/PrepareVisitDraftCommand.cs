using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Visits.Commands.PrepareVisitDraft;

public sealed record PrepareVisitDraftCommand(
    Guid Id,
    Guid? BriefingId,
    Guid? VisitorUserId = null,
    Guid? CustomerId = null,
    Guid? StoreId = null) : ICommand;
