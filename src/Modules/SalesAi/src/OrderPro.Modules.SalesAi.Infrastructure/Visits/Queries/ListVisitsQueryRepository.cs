using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.SalesAi.Infrastructure.Database.Queries;
using OrderPro.Modules.SalesAi.Application.Visits.Queries.ListVisits;

namespace OrderPro.Modules.SalesAi.Infrastructure.Visits.Queries;

internal sealed class ListVisitsQueryRepository(IDapperQueryExecutor<SalesAiQueryModule> executor) : IListVisitsQueryRepository
{
    public async Task<(int TotalCount, List<ListVisitsRow> Rows)> ReadAsync(ListVisitsQuery request, int page, int pageSize, string? search, bool hasUserMatch, bool hasCustomerMatch, bool hasStoreMatch, Guid[] matchedUserIds, Guid[] matchedCustomerIds, Guid[] matchedStoreIds, CancellationToken cancellationToken)
    {
        const string fromSql =
            """
            FROM [salesai].VisitSlots AS v
            WHERE (@VisitorUserId IS NULL OR v.VisitorUserId = @VisitorUserId)
              AND (@CustomerId IS NULL OR v.CustomerId = @CustomerId)
              AND (@StoreId IS NULL OR v.StoreId = @StoreId)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), v.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), v.VisitorUserId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), v.CustomerId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), v.StoreId) LIKE N'%' + @Search + N'%'
                    OR LOWER(v.Status) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasUserMatch = 1 AND v.VisitorUserId IN @UserIds)
                    OR (@HasCustomerMatch = 1 AND v.CustomerId IN @CustomerIds)
                    OR (@HasStoreMatch = 1 AND v.StoreId IN @StoreIds)
                  )
            """;
        var parameters = new
        {
            request.VisitorUserId,
            request.CustomerId,
            request.StoreId,
            Search = search,
            HasUserMatch = hasUserMatch ? 1 : 0,
            HasCustomerMatch = hasCustomerMatch ? 1 : 0,
            HasStoreMatch = hasStoreMatch ? 1 : 0,
            UserIds = hasUserMatch ? matchedUserIds : [Guid.Empty],
            CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty],
            StoreIds = hasStoreMatch ? matchedStoreIds : [Guid.Empty],
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await executor.ExecuteScalarAsync<int>(QueryConsistency.Strong, "SalesAi.ListVisits.ExecuteScalarAsync", $"SELECT COUNT(*) {fromSql};", parameters, cancellationToken);

        const string dataSql =
            $"""
            SELECT
                v.Id,
                v.VisitorUserId,
                v.CustomerId,
                v.StoreId,
                v.StartsAtUtc,
                v.EndsAtUtc,
                v.Status,
                v.DraftLinesJson,
                v.OutreachJson
            {fromSql}
            ORDER BY v.StartsAtUtc DESC, v.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows = (await executor.QueryAsync<ListVisitsRow>(QueryConsistency.Strong, "SalesAi.ListVisits.QueryAsync",
                dataSql,
                parameters, cancellationToken)).ToList();
        return (totalCount, rows);
    }
}
