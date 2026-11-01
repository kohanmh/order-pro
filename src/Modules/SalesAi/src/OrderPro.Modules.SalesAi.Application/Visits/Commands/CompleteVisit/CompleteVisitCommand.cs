using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Visits.Commands.CompleteVisit;

public sealed record CompleteVisitCommand(
    Guid Id,
    Guid? VisitorUserId = null,
    Guid? CustomerId = null,
    Guid? StoreId = null) : ICommand;
