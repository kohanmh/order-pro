using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.RouteStops.GetAdminRouteStops;
using StopListRow = OrderPro.Modules.Ordering.Application.Admin.Queries.RouteStops.GetAdminRouteStops.GetAdminRouteStopsQueryHandler.StopListRow;

namespace OrderPro.Modules.Ordering.Infrastructure.Admin.Queries;

internal sealed partial class AdminQueryRepository
{
    public async Task<(int totalCount, IReadOnlyList<GetAdminRouteStopsQueryHandler.StopListRow> rows)> GetAdminRouteStopsAsync(Guid? routeId, string? search, bool hasStatusMatch, string[] matchedStatuses, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [ordering].RouteStops AS s
            LEFT JOIN [ordering].DeliveryRoutes AS r ON r.Id = s.RouteId
            LEFT JOIN [ordering].Orders AS o ON o.Id = s.OrderId
            WHERE (@RouteId IS NULL OR s.RouteId = @RouteId)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), s.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), s.RouteId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), s.OrderId) LIKE N'%' + @Search + N'%'
                    OR ISNULL(r.RouteNumber, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(o.CustomerNameSnapshot, N'') LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(64), s.Status) LIKE N'%' + @Search + N'%'
                    OR ISNULL(s.RecipientName, N'') LIKE N'%' + @Search + N'%'
                    OR (@HasStatusMatch = 1 AND s.Status IN @Statuses)
                  )
            """;
        var filterParameters = new
        {
            RouteId = routeId,
            Search = search,
            HasStatusMatch = hasStatusMatch ? 1 : 0,
            Statuses = hasStatusMatch ? matchedStatuses : [string.Empty]
        };

        int totalCount = await executor.ExecuteScalarAsync<int>(QueryConsistency.Strong, "ordering.admin.getadminroutestops.count",
            $"SELECT COUNT(*) {baseSql};",
            filterParameters, cancellationToken);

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

        IReadOnlyList<GetAdminRouteStopsQueryHandler.StopListRow> rows = await executor.QueryAsync<GetAdminRouteStopsQueryHandler.StopListRow>(QueryConsistency.Strong, "ordering.admin.getadminroutestops.page",
            dataSql,
            new
            {
                filterParameters.RouteId,
                filterParameters.Search,
                filterParameters.HasStatusMatch,
                filterParameters.Statuses,
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            }, cancellationToken);
        return (totalCount, rows);
    }

}
