using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.GetRouteSchedule;

internal sealed class GetRouteScheduleQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetRouteScheduleQuery, RouteScheduleDetailResponse>
{
    public async Task<Result<RouteScheduleDetailResponse>> Handle(
        GetRouteScheduleQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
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

        DetailRow? row = await connection.QuerySingleOrDefaultAsync<DetailRow>(new CommandDefinition(
            sql,
            new { request.ScheduleId }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<RouteScheduleDetailResponse>(
                SalesRouteErrors.ScheduleNotFound(request.ScheduleId));
        }

        ScheduleSalesLineRef? salesLine = row.SalesLineId is Guid salesLineId
            ? new ScheduleSalesLineRef(salesLineId, row.SalesLineName ?? string.Empty)
            : null;

        return new RouteScheduleDetailResponse(
            row.Id,
            new ScheduleRouteRef(row.RouteId, row.RouteName ?? string.Empty),
            row.VisitorId,
            row.Weekday,
            row.CycleWeeks,
            row.CycleOffset,
            row.IsRecurring,
            row.StartDate,
            row.EndDate,
            row.IsActive,
            Convert.ToBase64String(row.RowVersion ?? []),
            salesLine,
            row.RouteSalesLineId,
            row.VisitorSalesLineId,
            row.LinesMatch);
    }

    private sealed record DetailRow(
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
        bool IsActive,
        byte[] RowVersion,
        Guid? RouteSalesLineId,
        Guid? VisitorSalesLineId,
        Guid? SalesLineId,
        string? SalesLineName,
        bool LinesMatch);
}
