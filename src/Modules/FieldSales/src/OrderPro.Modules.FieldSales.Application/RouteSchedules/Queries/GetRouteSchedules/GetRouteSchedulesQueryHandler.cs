using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.GetRouteSchedules;

internal sealed class GetRouteSchedulesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IIdentityApi identity)
    : IQueryHandler<GetRouteSchedulesQuery, IReadOnlyList<RouteScheduleListItemResponse>>
{
    public async Task<Result<IReadOnlyList<RouteScheduleListItemResponse>>> Handle(
        GetRouteSchedulesQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedUserIds = [];
        if (search is not null)
        {
            matchedUserIds =
            [
                .. (await identity.SearchUserIdsAsync(search, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasUserMatch = matchedUserIds.Length > 0;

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
