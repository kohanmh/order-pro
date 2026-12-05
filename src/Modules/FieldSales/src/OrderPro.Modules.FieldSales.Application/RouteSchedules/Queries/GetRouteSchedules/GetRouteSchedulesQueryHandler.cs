using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries;

namespace OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.GetRouteSchedules;

internal sealed class GetRouteSchedulesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetRouteSchedulesQuery, IReadOnlyList<RouteScheduleListItemResponse>>
{
    public async Task<Result<IReadOnlyList<RouteScheduleListItemResponse>>> Handle(
        GetRouteSchedulesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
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
            WHERE (@weekStart IS NULL OR s.EndDate IS NULL OR s.EndDate >= @weekStart)
              AND (@weekEnd IS NULL OR s.StartDate IS NULL OR s.StartDate <= @weekEnd)
            ORDER BY s.Weekday, s.RouteId, s.VisitorId;
            """;

        var parameters = new
        {
            WeekStart = request.WeekStart?.ToDateTime(TimeOnly.MinValue),
            WeekEnd = request.WeekEnd?.ToDateTime(TimeOnly.MinValue)
        };
        List<ListRow> rows = (await connection.QueryAsync<ListRow>(new CommandDefinition(sql, parameters, cancellationToken: cancellationToken))).AsList();
        return rows
            .Select(row => new RouteScheduleListItemResponse(
                row.Id,
                new ScheduleRouteRef(row.RouteId, row.RouteName ?? string.Empty),
                row.VisitorId,
                row.Weekday,
                row.CycleWeeks,
                row.CycleOffset,
                row.IsRecurring,
                row.StartDate,
                row.EndDate,
                row.IsActive))
            .ToList();
    }

    private sealed record ListRow(
        Guid Id,
        Guid RouteId,
        string? RouteName,
        Guid VisitorId,
        int Weekday,
        int CycleWeeks,
        int CycleOffset,
        bool IsRecurring,
        DateOnly? StartDate,
        DateOnly? EndDate,
        bool IsActive);
}
