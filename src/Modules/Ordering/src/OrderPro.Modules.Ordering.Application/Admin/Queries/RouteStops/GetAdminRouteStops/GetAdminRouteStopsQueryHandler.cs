using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.RouteStops.GetAdminRouteStops;

internal sealed class GetAdminRouteStopsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminRouteStopsQuery, PaginatedResult<AdminRouteStopResponse>>
{
    public async Task<Result<PaginatedResult<AdminRouteStopResponse>>> Handle(
        GetAdminRouteStopsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        Guid? routeId = request.RouteId is Guid id && id != Guid.Empty ? id : null;
        string? search = term.Length == 0 ? null : term;
        string[] matchedStatuses = search is null ? [] : OrderingStatusDisplay.RouteStopStatusesMatching(search);
        bool hasStatusMatch = matchedStatuses.Length > 0;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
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

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {baseSql};",
            filterParameters, cancellationToken: cancellationToken));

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
                filterParameters.RouteId,
                filterParameters.Search,
                filterParameters.HasStatusMatch,
                filterParameters.Statuses,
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
