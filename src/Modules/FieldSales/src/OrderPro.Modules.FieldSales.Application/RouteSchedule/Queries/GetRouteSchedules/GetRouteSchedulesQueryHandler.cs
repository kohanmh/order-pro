using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Text;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Schedules;

namespace OrderPro.Modules.FieldSales.Application.RouteSchedule.Queries.GetRouteSchedules;

internal sealed class GetRouteSchedulesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetRouteSchedulesQuery, IReadOnlyList<RouteScheduleResponse>>
{
    public async Task<Result<IReadOnlyList<RouteScheduleResponse>>> Handle(
        GetRouteSchedulesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                s.Id, s.RouteId, s.VisitorId, s.Weekday, s.CycleWeeks, s.CycleOffset, s.IsActive, s.RowVersion,
                r.SalesLineId AS RouteSalesLineId,
                vp.SalesLineId AS VisitorSalesLineId,
                CAST(
                    CASE
                        WHEN (r.SalesLineId IS NULL AND vp.SalesLineId IS NULL)
                          OR (r.SalesLineId = vp.SalesLineId)
                        THEN 1 ELSE 0
                    END AS bit) AS LinesMatch
            FROM [fieldsales].RouteSchedules AS s
            INNER JOIN [fieldsales].SalesRoutes AS r ON r.Id = s.RouteId
            INNER JOIN [fieldsales].VisitorProfiles AS vp ON vp.Id = s.VisitorId
            ORDER BY s.Weekday, s.RouteId, s.VisitorId;
            """;

        List<ScheduleMapper.ScheduleRow> rows =
            (await connection.QueryAsync<ScheduleMapper.ScheduleRow>(sql)).AsList();
        return rows.Select(row => ScheduleMapper.Map(row)).ToList();
    }
}
