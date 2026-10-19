using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Opportunities.Commands.DismissOpportunity;

public sealed record DismissOpportunityCommand(Guid Id) : ICommand;
