using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Visits.Commands.CompleteVisit;

public sealed record CompleteVisitCommand(Guid Id) : ICommand;
