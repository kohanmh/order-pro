using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.SalesAi.Infrastructure.Database.Queries;
using OrderPro.Modules.SalesAi.Application.Opportunities.Queries.GetSalesOpportunities;

namespace OrderPro.Modules.SalesAi.Infrastructure.Opportunities.Queries;

internal sealed class GetSalesOpportunitiesQueryRepository(IDapperQueryExecutor<SalesAiQueryModule> executor) : IGetSalesOpportunitiesQueryRepository
{
    public async Task<(int TotalCount, List<GetSalesOpportunitiesRow> Rows)> ReadAsync(int page, int pageSize, string? search, bool hasCustomerMatch, bool hasStoreMatch, bool hasProductMatch, bool hasTypeMatch, Guid[] matchedCustomerIds, Guid[] matchedStoreIds, Guid[] matchedProductIds, string[] matchedTypes, CancellationToken cancellationToken)
    {
        const string fromSql =
            """
            FROM [salesai].Opportunities AS o
            WHERE (
                @Search IS NULL
                OR CONVERT(nvarchar(36), o.Id) LIKE N'%' + @Search + N'%'
                OR LOWER(o.Title) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(o.OpportunityType) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(o.Status) LIKE '%' + LOWER(@Search) + '%'
                OR CONVERT(nvarchar(36), o.CustomerId) LIKE N'%' + @Search + N'%'
                OR CONVERT(nvarchar(36), o.StoreId) LIKE N'%' + @Search + N'%'
                OR CONVERT(nvarchar(36), o.ProductId) LIKE N'%' + @Search + N'%'
                OR (@HasCustomerMatch = 1 AND o.CustomerId IN @CustomerIds)
                OR (@HasStoreMatch = 1 AND o.StoreId IN @StoreIds)
                OR (@HasProductMatch = 1 AND o.ProductId IN @ProductIds)
                OR (@HasTypeMatch = 1 AND o.OpportunityType IN @Types)
            )
            """;

        var filter = new
        {
            Search = search,
            HasCustomerMatch = hasCustomerMatch ? 1 : 0,
            HasStoreMatch = hasStoreMatch ? 1 : 0,
            HasProductMatch = hasProductMatch ? 1 : 0,
            HasTypeMatch = hasTypeMatch ? 1 : 0,
            CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty],
            StoreIds = hasStoreMatch ? matchedStoreIds : [Guid.Empty],
            ProductIds = hasProductMatch ? matchedProductIds : [Guid.Empty],
            Types = hasTypeMatch ? matchedTypes : [string.Empty]
        };
        int totalCount = await executor.ExecuteScalarAsync<int>(QueryConsistency.Eventual, "SalesAi.GetSalesOpportunities.ExecuteScalarAsync", $"SELECT COUNT(*) {fromSql};", filter, cancellationToken);

        const string dataSql =
            $"""
            SELECT
                o.Id,
                o.CustomerId,
                o.StoreId,
                o.ProductId,
                o.Title,
                o.OpportunityType,
                o.Score,
                o.Status,
                o.DetectedAtUtc
            {fromSql}
            ORDER BY o.DetectedAtUtc DESC, o.Id
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows = (await executor.QueryAsync<GetSalesOpportunitiesRow>(QueryConsistency.Eventual, "SalesAi.GetSalesOpportunities.QueryAsync",
            dataSql,
            new
            {
                filter.Search,
                filter.HasCustomerMatch,
                filter.HasStoreMatch,
                filter.HasProductMatch,
                filter.HasTypeMatch,
                filter.CustomerIds,
                filter.StoreIds,
                filter.ProductIds,
                filter.Types,
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            }, cancellationToken)).ToList();
        return (totalCount, rows);
    }
}
