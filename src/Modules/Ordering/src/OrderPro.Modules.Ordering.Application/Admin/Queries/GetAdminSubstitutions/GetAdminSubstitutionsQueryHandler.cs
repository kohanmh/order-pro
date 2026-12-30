using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Ordering.Application.Shipments;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminSubstitutions;

internal sealed class GetAdminSubstitutionsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogProductDirectoryApi catalog)
    : IQueryHandler<GetAdminSubstitutionsQuery, PaginatedResult<ProductSubstitutionResponse>>
{
    public async Task<Result<PaginatedResult<ProductSubstitutionResponse>>> Handle(
        GetAdminSubstitutionsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedProductIds = [];
        if (search is not null)
        {
            matchedProductIds =
            [
                .. (await catalog.SearchProductIdsAsync(search, includeInactive: true, cancellationToken))
                    .Where(item => item != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasProductMatch = matchedProductIds.Length > 0;
        string[] matchedStatuses = search is null ? [] : OrderingStatusDisplay.SubstitutionStatusesMatching(search);
        bool hasStatusMatch = matchedStatuses.Length > 0;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [ordering].ProductSubstitutions AS s
            LEFT JOIN [ordering].OrderLines AS l ON l.Id = s.OrderLineId
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), s.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), s.OrderLineId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), s.SubstituteProductId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(20), s.Status) LIKE N'%' + @Search + N'%'
                    OR ISNULL(s.Reason, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(l.ProductNameSnapshot, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(l.ProductSkuSnapshot, N'') LIKE N'%' + @Search + N'%'
                    OR (@HasProductMatch = 1 AND s.SubstituteProductId IN @ProductIds)
                    OR (@HasStatusMatch = 1 AND s.Status IN @Statuses)
                  )
            """;
        var filterParameters = new
        {
            Search = search,
            HasProductMatch = hasProductMatch ? 1 : 0,
            ProductIds = hasProductMatch ? matchedProductIds : [Guid.Empty],
            HasStatusMatch = hasStatusMatch ? 1 : 0,
            Statuses = hasStatusMatch ? matchedStatuses : [string.Empty]
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {baseSql};",
            filterParameters,
            cancellationToken: cancellationToken));
        string sql =
            $"""
            SELECT
                s.Id,
                s.OrderLineId,
                s.SubstituteProductId,
                s.Quantity,
                s.UnitPriceMinorUnits,
                s.Status,
                s.Reason
            {baseSql}
            ORDER BY s.CreatedAtUtc DESC, s.Id DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;
        List<ProductSubstitutionResponse> rows =
            (await connection.QueryAsync<ProductSubstitutionResponse>(new CommandDefinition(
                sql,
                new
                {
                    filterParameters.Search,
                    filterParameters.HasProductMatch,
                    filterParameters.ProductIds,
                    filterParameters.HasStatusMatch,
                    filterParameters.Statuses,
                    Offset = (page - 1) * pageSize,
                    PageSize = pageSize
                }, cancellationToken: cancellationToken))).AsList();
        List<ProductSubstitutionResponse> items =
        [
            .. rows.Select(row => row with { Status = OrderingStatusDisplay.Substitution(row.Status) })
        ];
        return new PaginatedResult<ProductSubstitutionResponse>(items, page, pageSize, totalCount);
    }
}
