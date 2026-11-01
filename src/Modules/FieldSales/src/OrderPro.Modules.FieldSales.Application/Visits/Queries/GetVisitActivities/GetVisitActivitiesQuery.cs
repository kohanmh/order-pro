using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitActivities;

public sealed record GetVisitActivitiesQuery(Guid VisitId)
    : IQuery<IReadOnlyList<VisitActivityResponse>>;

