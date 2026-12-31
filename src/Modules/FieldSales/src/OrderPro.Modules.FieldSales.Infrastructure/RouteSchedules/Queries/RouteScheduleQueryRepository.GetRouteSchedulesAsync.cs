using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Identity.PublicApi;

using OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.GetRouteSchedules;
using OrderPro.Modules.FieldSales.Application.RouteSchedules;
using OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.RouteSchedules.Queries;

internal sealed partial class RouteScheduleQueryRepository
{
    public async Task<List<ListRow>> GetRouteSchedulesAsync(GetRouteSchedulesQuery request, string? search, bool hasUserMatch, Guid[] matchedUserIds, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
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
                s.IsActive
            FROM [fieldsales].RouteSchedules AS s
            INNER JOIN [fieldsales].SalesRoutes AS r ON r.Id = s.RouteId
            LEFT JOIN [fieldsales].VisitorProfiles AS p ON p.Id = s.VisitorId
            WHERE (@weekStart IS NULL OR s.EndDate IS NULL OR s.EndDate >= @weekStart)
              AND (@weekEnd IS NULL OR s.StartDate IS NULL OR s.StartDate <= @weekEnd)
              AND (
                    @Search IS NULL
                    OR r.Name LIKE N'%' + @Search + N'%'
                    OR ISNULL(p.Code, N'') LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), s.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), s.RouteId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), s.VisitorId) LIKE N'%' + @Search + N'%'
                    OR (@HasUserMatch = 1 AND p.UserId IN @UserIds)
                  )
            ORDER BY s.Weekday, s.RouteId, s.VisitorId;
            """;

        var parameters = new
        {
            WeekStart = request.WeekStart?.ToDateTime(TimeOnly.MinValue),
            WeekEnd = request.WeekEnd?.ToDateTime(TimeOnly.MinValue),
            Search = search,
            HasUserMatch = hasUserMatch ? 1 : 0,
            UserIds = hasUserMatch ? matchedUserIds : [Guid.Empty]
        };
        var rows = (await executor.QueryAsync<ListRow>(QueryConsistency.Eventual, "fieldsales.GetRouteSchedules.QueryAsync", sql, parameters, cancellationToken)).ToList();
        return rows;
    }
}
