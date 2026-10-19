using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Visits.Commands.CancelVisit;

public sealed record CancelVisitCommand(Guid Id) : ICommand;
