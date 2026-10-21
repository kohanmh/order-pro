using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Visits.Queries.GetVisit;

public sealed record GetVisitQuery(Guid Id) : IQuery<VisitResponse>;
