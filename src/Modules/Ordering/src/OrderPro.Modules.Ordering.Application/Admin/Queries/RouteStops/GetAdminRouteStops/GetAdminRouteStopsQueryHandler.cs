using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminRouteStops;

internal sealed class GetAdminRouteStopsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminRouteStopsQuery, PaginatedResult<AdminRouteStopResponse>>
{
    public async Task<Result<PaginatedResult<AdminRouteStopResponse>>> Handle(
        GetAdminRouteStopsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize < 1 ? 10 : request.PageSize;
        if (pageSize > 100)
        {
            pageSize = 100;
        }

        Guid? routeId = request.RouteId is Guid id && id != Guid.Empty ? id : null;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string baseSql =
            """
            FROM [ordering].RouteStops AS s
            INNER JOIN [ordering].DeliveryRoutes AS r ON r.Id = s.RouteId
            INNER JOIN [ordering].Orders AS o ON o.Id = s.OrderId
            WHERE (@RouteId IS NULL OR s.RouteId = @RouteId)
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(
            $"SELECT COUNT(*) {baseSql};",
            new { RouteId = routeId });

        string dataSql =
            $"""
            SELECT
                s.Id,
                r.Id AS RouteId,
                r.RouteNumber AS RouteName,
                o.Id AS OrderId,
                o.CustomerNameSnapshot AS Customer,
                s.Status,
                s.RecipientName
            {baseSql}
            ORDER BY r.ServiceDate DESC, s.Sequence, s.Id
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<StopListRow> rows = (await connection.QueryAsync<StopListRow>(
            dataSql,
            new
            {
                RouteId = routeId,
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            })).AsList();

        List<AdminRouteStopResponse> items =
        [
            .. rows.Select(row => new AdminRouteStopResponse(
                row.Id,
                new AdminRouteStopRouteRef(row.RouteId, row.RouteName),
                new AdminRouteStopOrderRef(row.OrderId, row.Customer),
                row.Status,
                row.RecipientName))
        ];

        return new PaginatedResult<AdminRouteStopResponse>(items, page, pageSize, totalCount);
    }

    private sealed record StopListRow(
        Guid Id,
        Guid RouteId,
        string RouteName,
        Guid OrderId,
        string Customer,
        string Status,
        string RecipientName);
}
