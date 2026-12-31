using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Identity.PublicApi;

using OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.GetRouteSchedules;
using OrderPro.Modules.FieldSales.Application.RouteSchedules;
using OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.Persistence;

internal partial interface IRouteScheduleQueryRepository : IQueryRepository
{
    Task<List<ListRow>> GetRouteSchedulesAsync(GetRouteSchedulesQuery request, string? search, bool hasUserMatch, Guid[] matchedUserIds, CancellationToken cancellationToken);
}
