using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Visits.Commands.DeleteVisit;

public sealed record DeleteVisitCommand(Guid Id) : ICommand;
