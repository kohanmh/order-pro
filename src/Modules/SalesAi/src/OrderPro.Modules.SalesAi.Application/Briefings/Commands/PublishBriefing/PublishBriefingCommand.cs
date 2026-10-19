using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Commands.PublishBriefing;

public sealed record PublishBriefingCommand(Guid Id) : ICommand;
