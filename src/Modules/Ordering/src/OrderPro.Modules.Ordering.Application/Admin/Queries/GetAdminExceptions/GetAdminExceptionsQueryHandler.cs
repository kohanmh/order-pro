using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminExceptions;

internal sealed class GetAdminExceptionsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminExceptionsQuery, PaginatedResult<AdminExceptionResponse>>
{
    public async Task<Result<PaginatedResult<AdminExceptionResponse>>> Handle(
        GetAdminExceptionsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;
        string[] matchedStatuses = search is null ? [] : OrderingStatusDisplay.OrderExceptionStatusesMatching(search);
        bool hasStatusMatch = matchedStatuses.Length > 0;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [ordering].OrderExceptions AS e
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), e.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), e.OrderLineId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(20), e.ExceptionType) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(20), e.Status) LIKE N'%' + @Search + N'%'
                    OR ISNULL(e.Description, N'') LIKE N'%' + @Search + N'%'
                    OR (@HasStatusMatch = 1 AND e.Status IN @Statuses)
                  )
            """;
        var filterParameters = new
        {
            Search = search,
            HasStatusMatch = hasStatusMatch ? 1 : 0,
            Statuses = hasStatusMatch ? matchedStatuses : [string.Empty]
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(
                $"SELECT COUNT(*) {baseSql};",
                filterParameters,
                cancellationToken: cancellationToken));
        string sql =
            $"""
            SELECT
                e.Id,
                e.OrderLineId,
                e.ExceptionType,
                e.Quantity,
                e.Status,
                e.Description,
                e.CreatedAtUtc
            {baseSql}
            ORDER BY e.CreatedAtUtc DESC, e.Id DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;
        List<AdminExceptionResponse> rows = (await connection.QueryAsync<AdminExceptionResponse>(
            new CommandDefinition(sql,
            new
            {
                filterParameters.Search,
                filterParameters.HasStatusMatch,
                filterParameters.Statuses,
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            }, cancellationToken: cancellationToken))).AsList();
        List<AdminExceptionResponse> items =
        [
            .. rows.Select(row => row with { Status = OrderingStatusDisplay.OrderException(row.Status) })
        ];
        return new PaginatedResult<AdminExceptionResponse>(items, page, pageSize, totalCount);
    }
}
