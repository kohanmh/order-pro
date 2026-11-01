using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Visits.Queries.GetVisit;

public sealed record GetVisitQuery(
    Guid Id,
    Guid? VisitorUserId = null,
    Guid? CustomerId = null,
    Guid? StoreId = null) : IQuery<VisitResponse>;
