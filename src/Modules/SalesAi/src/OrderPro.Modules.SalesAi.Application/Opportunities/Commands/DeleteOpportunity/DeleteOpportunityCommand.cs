using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Opportunities.Commands.DeleteOpportunity;

public sealed record DeleteOpportunityCommand(Guid Id) : ICommand;
