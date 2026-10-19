using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Visits.Commands.PrepareVisitDraft;

public sealed record PrepareVisitDraftCommand(Guid Id, Guid? BriefingId) : ICommand;
