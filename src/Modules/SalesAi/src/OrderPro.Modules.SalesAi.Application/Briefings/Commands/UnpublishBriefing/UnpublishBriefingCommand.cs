using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Commands.UnpublishBriefing;

public sealed record UnpublishBriefingCommand(Guid Id) : ICommand;
