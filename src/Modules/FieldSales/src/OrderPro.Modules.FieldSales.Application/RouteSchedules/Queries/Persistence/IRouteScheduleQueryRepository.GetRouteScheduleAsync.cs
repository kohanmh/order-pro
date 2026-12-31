using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

using OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.GetRouteSchedule;
using OrderPro.Modules.FieldSales.Application.RouteSchedules;

namespace OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.Persistence;

internal partial interface IRouteScheduleQueryRepository : IQueryRepository
{
    Task<DetailRow?> GetRouteScheduleAsync(GetRouteScheduleQuery request, CancellationToken cancellationToken);
}
