using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Schedules;

namespace OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.GetRouteSchedules;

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
                s.Id, s.RouteId, s.VisitorId, s.Weekday, s.CycleWeeks, s.CycleOffset, s.IsRecurring, s.StartDate, s.EndDate, s.IsActive, s.RowVersion,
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
            WHERE (@weekStart IS NULL OR s.EndDate IS NULL OR s.EndDate >= @weekStart)
              AND (@weekEnd IS NULL OR s.StartDate IS NULL OR s.StartDate <= @weekEnd)
            ORDER BY s.Weekday, s.RouteId, s.VisitorId;
            """;

        var parameters = new
        {
            WeekStart = request.WeekStart?.ToDateTime(TimeOnly.MinValue),
            WeekEnd = request.WeekEnd?.ToDateTime(TimeOnly.MinValue)
        };
        List<ScheduleMapper.ScheduleRow> rows =
            (await connection.QueryAsync<ScheduleMapper.ScheduleRow>(sql, parameters)).AsList();
        return rows.Select(row => ScheduleMapper.Map(row)).ToList();
    }
}
