using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminExceptions;


namespace OrderPro.Modules.Ordering.Infrastructure.Admin.Queries;

internal sealed partial class AdminQueryRepository
{
    public async Task<(int totalCount, IReadOnlyList<AdminExceptionResponse> rows)> GetAdminExceptionsAsync(string? search, bool hasStatusMatch, string[] matchedStatuses, int page, int pageSize, CancellationToken cancellationToken)
    {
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

        int totalCount = await executor.ExecuteScalarAsync<int>(QueryConsistency.Strong, "ordering.admin.getadminexceptions.count",
                $"SELECT COUNT(*) {baseSql};",
                filterParameters, cancellationToken);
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
        IReadOnlyList<AdminExceptionResponse> rows = await executor.QueryAsync<AdminExceptionResponse>(QueryConsistency.Strong, "ordering.admin.getadminexceptions.page", sql,
            new
            {
                filterParameters.Search,
                filterParameters.HasStatusMatch,
                filterParameters.Statuses,
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            }, cancellationToken);
        return (totalCount, rows);
    }

}
