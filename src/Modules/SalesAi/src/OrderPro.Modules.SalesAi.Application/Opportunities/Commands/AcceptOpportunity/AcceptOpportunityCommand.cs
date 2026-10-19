using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Opportunities.Commands.AcceptOpportunity;

public sealed record AcceptOpportunityCommand(Guid Id) : ICommand;
