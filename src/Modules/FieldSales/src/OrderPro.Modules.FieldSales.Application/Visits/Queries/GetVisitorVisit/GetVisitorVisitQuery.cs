using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisits;

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisit;

public sealed record GetVisitorVisitQuery(Guid SubjectId, Guid VisitId) : IQuery<RouteVisitResponse>;
