using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.SalesAi.Application.Briefings.Commands.WriteBriefing;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Commands.UpdateBriefing;

public sealed record UpdateBriefingCommand(
    Guid Id,
    Guid VisitorUserId,
    DateOnly BriefingDate,
    string Body,
    WriteBriefingDetails Details) : ICommand;
