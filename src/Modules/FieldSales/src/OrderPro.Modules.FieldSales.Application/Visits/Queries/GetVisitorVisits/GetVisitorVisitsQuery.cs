using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisits;

public sealed record GetVisitorVisitsQuery(Guid SubjectId, DateOnly? Day)
    : IQuery<IReadOnlyList<RouteVisitResponse>>;
