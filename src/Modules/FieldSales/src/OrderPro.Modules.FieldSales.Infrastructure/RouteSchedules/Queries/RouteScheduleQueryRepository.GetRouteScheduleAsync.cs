using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

using OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.GetRouteSchedule;
using OrderPro.Modules.FieldSales.Application.RouteSchedules;
using OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.RouteSchedules.Queries;

internal sealed partial class RouteScheduleQueryRepository
{
    public async Task<DetailRow?> GetRouteScheduleAsync(GetRouteScheduleQuery request, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT TOP (1)
                s.Id,
                s.RouteId,
                r.Name AS RouteName,
                s.VisitorId,
                s.Weekday,
                s.CycleWeeks,
                s.CycleOffset,
                s.IsRecurring,
                s.StartDate,
                s.EndDate,
                s.IsActive,
                s.RowVersion,
                r.SalesLineId AS RouteSalesLineId,
                vp.SalesLineId AS VisitorSalesLineId,
                COALESCE(r.SalesLineId, vp.SalesLineId) AS SalesLineId,
                sl.Name AS SalesLineName,
                CAST(
                    CASE
                        WHEN (r.SalesLineId IS NULL AND vp.SalesLineId IS NULL)
                          OR (r.SalesLineId = vp.SalesLineId)
                        THEN 1 ELSE 0
                    END AS bit) AS LinesMatch
            FROM [fieldsales].RouteSchedules AS s
            INNER JOIN [fieldsales].SalesRoutes AS r ON r.Id = s.RouteId
            INNER JOIN [fieldsales].VisitorProfiles AS vp ON vp.Id = s.VisitorId
            LEFT JOIN [fieldsales].SalesLines AS sl
                ON sl.Id = COALESCE(r.SalesLineId, vp.SalesLineId)
            WHERE s.Id = @ScheduleId;
            """;

        DetailRow? row = await executor.QuerySingleOrDefaultAsync<DetailRow>(QueryConsistency.Strong, "fieldsales.GetRouteSchedule.QuerySingleOrDefaultAsync", sql,
            new { request.ScheduleId }, cancellationToken);
        return row;
    }
}
