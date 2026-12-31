using OrderPro.Modules.FieldSales.Application.Visits.Queries.Persistence;
using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.Ordering.PublicApi;

using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitActivities;
using OrderPro.Modules.FieldSales.Application.Visits;
using OrderPro.Modules.FieldSales.Application.Visits.Queries;

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.Persistence;

internal partial interface IVisitQueryRepository : IQueryRepository
{
    Task<List<VisitActivityResponse>> GetVisitActivitiesRowsAsync(GetVisitActivitiesQuery request, Guid userId, CancellationToken cancellationToken);
}
