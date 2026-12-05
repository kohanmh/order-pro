using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.RouteStops;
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
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, string.Empty);

        Guid? routeId = request.RouteId is Guid id && id != Guid.Empty ? id : null;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [ordering].RouteStops AS s
            LEFT JOIN [ordering].DeliveryRoutes AS r ON r.Id = s.RouteId
            LEFT JOIN [ordering].Orders AS o ON o.Id = s.OrderId
            WHERE (@RouteId IS NULL OR s.RouteId = @RouteId)
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {baseSql};",
            new { RouteId = routeId }, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                s.Id,
                ISNULL(r.Id, s.RouteId) AS RouteId,
                ISNULL(r.RouteNumber, N'') AS RouteName,
                ISNULL(o.Id, s.OrderId) AS OrderId,
                ISNULL(o.CustomerNameSnapshot, N'') AS Customer,
                CONVERT(nvarchar(64), s.Status) AS Status,
                ISNULL(s.RecipientName, N'') AS RecipientName,
                CAST(CASE WHEN NULLIF(LTRIM(RTRIM(s.ProofPhotoObjectKey)), N'') IS NULL THEN 0 ELSE 1 END AS bit) AS HasPhoto,
                CAST(CASE WHEN NULLIF(LTRIM(RTRIM(s.ProofSignatureObjectKey)), N'') IS NULL THEN 0 ELSE 1 END AS bit) AS HasSignature
            {baseSql}
            ORDER BY ISNULL(CONVERT(datetime2, r.ServiceDate), '0001-01-01') DESC, s.Sequence, s.Id
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<StopListRow> rows = (await connection.QueryAsync<StopListRow>(new CommandDefinition(
            dataSql,
            new
            {
                RouteId = routeId,
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            }, cancellationToken: cancellationToken))).AsList();

        List<AdminRouteStopResponse> items =
        [
            .. rows.Select(row => new AdminRouteStopResponse(
                row.Id,
                new AdminRouteStopRouteRef(row.RouteId, row.RouteName),
                new AdminRouteStopOrderRef(row.OrderId, row.Customer),
                OrderingStatusDisplay.RouteStop(row.Status),
                row.RecipientName,
                row.HasPhoto,
                row.HasSignature))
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
        string RecipientName,
        bool HasPhoto,
        bool HasSignature);
}
