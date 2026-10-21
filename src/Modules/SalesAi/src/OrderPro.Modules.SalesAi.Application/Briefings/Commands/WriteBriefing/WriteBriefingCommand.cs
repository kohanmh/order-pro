using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Commands.WriteBriefing;

public sealed record WriteBriefingCommand(
    Guid VisitorUserId,
    DateOnly BriefingDate,
    string Body,
    WriteBriefingDetails? Details = null) : ICommand<Guid>;
