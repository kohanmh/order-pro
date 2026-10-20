using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Commands.DeleteBriefing;

public sealed record DeleteBriefingCommand(Guid Id) : ICommand;
