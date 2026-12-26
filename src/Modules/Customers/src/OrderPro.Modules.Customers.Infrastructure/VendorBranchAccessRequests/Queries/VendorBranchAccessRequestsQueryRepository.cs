using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Queries;
using OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Queries.GetVendorBranchAccessRequests;

namespace OrderPro.Modules.Customers.Infrastructure.VendorBranchAccessRequests;

internal sealed class VendorBranchAccessRequestsQueryRepository(IDapperQueryExecutor<CustomersQueryModule> executor) : IVendorBranchAccessRequestsQueryRepository
{
    public Task<int?> GetLatestVendorBranchAccessRequestStatusAsync(Guid customerId, Guid storeId, Guid vendorId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT TOP (1) [Status]
            FROM [customers].[VendorBranchAccessRequests]
            WHERE [StoreId] = @StoreId AND [CustomerId] = @CustomerId AND [VendorId] = @VendorId
            ORDER BY [RequestedAtUtc] DESC, [Id] DESC;
            """;

        return executor.QuerySingleOrDefaultAsync<int?>(QueryConsistency.Strong, "Customers.GetLatestVendorBranchAccessRequestStatus", sql, new { CustomerId = customerId, StoreId = storeId, VendorId = vendorId }, cancellationToken);
    }

    public async Task<(int TotalCount, IReadOnlyList<VendorBranchAccessRequestRow> Items)> GetVendorBranchAccessRequestsAsync(int? status, string? tagCode, string storeName, string? vendorIds, bool useContains, bool paginated, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string fromSql =
            """
            FROM [customers].[VendorBranchAccessRequests] AS r
            INNER JOIN [customers].[Stores] AS s ON s.Id = r.StoreId
            INNER JOIN [customers].[Customers] AS c ON c.Id = r.CustomerId
            CROSS APPLY (VALUES (
                LOWER(REPLACE(TRANSLATE(s.Name, @SearchSource, @SearchTarget), N' ', N'')),
                LOWER(REPLACE(TRANSLATE(s.TagCode, @SearchSource, @SearchTarget), N' ', N''))
            )) AS search (StoreName, TagCode)
            WHERE (@Status IS NULL OR r.Status = @Status)
              AND (@TagCode = N'' OR search.TagCode = @TagCode)
              AND (@StoreName = N''
                  OR search.StoreName LIKE @StoreName + N'%'
                  OR (@UseContains = 1 AND search.StoreName LIKE N'%' + @StoreName + N'%'))
              AND (@VendorIds IS NULL OR r.VendorId IN (
                  SELECT Id FROM OPENJSON(@VendorIds) WITH (Id uniqueidentifier '$')
              ))
            """;

        const string dataSql =
            $"""
            SELECT r.Id, s.Name AS StoreName, c.Name AS CustomerName,
                   r.VendorId, s.TagCode, r.Status, r.RequestedAtUtc
            {fromSql}
            ORDER BY r.RequestedAtUtc DESC, r.Id DESC
            """;

        (string source, string target) = PersianSearchText.GetCharacterTranslations();
        var parameters = new Dictionary<string, object?>
        {
            ["Status"] = status,
            ["TagCode"] = PersianSearchText.NormalizeCollapsed(tagCode),
            ["StoreName"] = new QuerySearchTerm(storeName),
            ["VendorIds"] = vendorIds,
            ["UseContains"] = useContains ? 1 : 0,
            ["SearchSource"] = source,
            ["SearchTarget"] = target,
            ["Offset"] = (page - 1L) * pageSize,
            ["PageSize"] = pageSize
        };

        const string queryId = "Customers.GetVendorBranchAccessRequests";
        if (paginated)
        {
            const string pageSql = $"SELECT COUNT(*) {fromSql};{dataSql} OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;";
            return await executor.QueryPageAsync<VendorBranchAccessRequestRow>(QueryConsistency.Eventual, queryId, pageSql, parameters, cancellationToken);
        }

        IReadOnlyList<VendorBranchAccessRequestRow> items = await executor.QueryAsync<VendorBranchAccessRequestRow>(
            QueryConsistency.Eventual, queryId, dataSql, parameters, cancellationToken);
        return (items.Count, items);
    }
}
