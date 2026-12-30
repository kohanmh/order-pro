using OrderPro.Modules.Inventory.Application.CycleCounts;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Application.CycleCounts.Queries.GetCycleCount;
using OrderPro.Modules.Inventory.Application.CycleCounts.Queries.GetCycleCounts;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Inventory.Application.CycleCounts.Queries;
using OrderPro.Modules.Inventory.Infrastructure.Stocks.Queries;

namespace OrderPro.Modules.Inventory.Infrastructure.CycleCounts.Queries;

internal sealed class CycleCountsQueryRepository(IDapperQueryExecutor<InventoryQueryModule> executor) : ICycleCountsQueryRepository
{
    public Task<CycleCountMapping.CountRow?> GetCycleCountHeaderAsync(Guid cycleCountId, CancellationToken cancellationToken)
    {
        string headerSql =
            $"""
            SELECT
                c.[Id] AS {nameof(CycleCountMapping.CountRow.Id)},
                c.[CountNumber] AS {nameof(CycleCountMapping.CountRow.CountNumber)},
                c.[WarehouseId] AS {nameof(CycleCountMapping.CountRow.WarehouseId)},
                c.[Status] AS {nameof(CycleCountMapping.CountRow.Status)},
                c.[CountedAtUtc] AS {nameof(CycleCountMapping.CountRow.CountedAtUtc)},
                c.[PostedAtUtc] AS {nameof(CycleCountMapping.CountRow.PostedAtUtc)},
                (SELECT COUNT(*) FROM [inventory].[CycleCountLines] AS l WHERE l.[CycleCountId] = c.[Id])
                    AS {nameof(CycleCountMapping.CountRow.LineCount)},
                c.[RowVersion] AS {nameof(CycleCountMapping.CountRow.RowVersion)},
                w.[Name] AS {nameof(CycleCountMapping.CountRow.WarehouseName)}
            FROM [inventory].[CycleCounts] AS c
            INNER JOIN [inventory].[Warehouses] AS w ON w.[Id] = c.[WarehouseId]
            WHERE c.[Id] = @CycleCountId;
            """;
        return executor.QuerySingleOrDefaultAsync<CycleCountMapping.CountRow>(QueryConsistency.Eventual, "inventory.GetCycleCountHeader", headerSql, new { CycleCountId = cycleCountId }, cancellationToken);
    }

    public async Task<List<GetCycleCountQueryHandler.CountLineRow>> GetCycleCountLinesAsync(Guid cycleCountId, CancellationToken cancellationToken)
    {
        string linesSql =
            $"""
            SELECT
                l.[Id] AS {nameof(GetCycleCountQueryHandler.CountLineRow.Id)},
                l.[LotId] AS {nameof(GetCycleCountQueryHandler.CountLineRow.LotId)},
                l.[CountedQuantity] AS {nameof(GetCycleCountQueryHandler.CountLineRow.CountedQuantity)},
                l.[SystemQuantity] AS {nameof(GetCycleCountQueryHandler.CountLineRow.SystemQuantity)},
                l.[VarianceQuantity] AS {nameof(GetCycleCountQueryHandler.CountLineRow.VarianceQuantity)},
                l.[Reason] AS {nameof(GetCycleCountQueryHandler.CountLineRow.Reason)},
                lot.[LotNumber] AS {nameof(GetCycleCountQueryHandler.CountLineRow.LotNumber)},
                lot.[ProductId] AS {nameof(GetCycleCountQueryHandler.CountLineRow.ProductId)}
            FROM [inventory].[CycleCountLines] AS l
            INNER JOIN [inventory].[InventoryLots] AS lot ON lot.[Id] = l.[LotId]
            WHERE l.[CycleCountId] = @CycleCountId;
            """;
        return (await executor.QueryAsync<GetCycleCountQueryHandler.CountLineRow>(QueryConsistency.Eventual, "inventory.GetCycleCountLines", linesSql, new { CycleCountId = cycleCountId }, cancellationToken)).ToList();
    }

    public Task<int> GetCycleCountsCountAsync(string? status, Guid? warehouseId, string? search, CancellationToken cancellationToken)
    {
        const string fromSql =
            """
            FROM [inventory].[CycleCounts] AS c
            INNER JOIN [inventory].[Warehouses] AS w ON w.[Id] = c.[WarehouseId]
            WHERE (@Status IS NULL OR c.[Status] = @Status)
              AND (@WarehouseId IS NULL OR c.[WarehouseId] = @WarehouseId)
              AND (
                    @Search IS NULL
                    OR c.[CountNumber] LIKE N'%' + @Search + N'%'
                    OR c.[Status] LIKE N'%' + @Search + N'%'
                    OR w.[Name] LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), c.[Id]) LIKE N'%' + @Search + N'%'
                  )
            """;
        string countSql = $"SELECT COUNT(*) {fromSql}";
        return executor.ExecuteScalarAsync<int>(QueryConsistency.Eventual, "inventory.GetCycleCountsCount", countSql, new { Status = status, WarehouseId = warehouseId, Search = search }, cancellationToken);
    }

    public async Task<List<CycleCountMapping.CountRow>> GetCycleCountsRowsAsync(string? status, Guid? warehouseId, string? search, int offset, int pageSize, CancellationToken cancellationToken)
    {
        const string fromSql =
            """
            FROM [inventory].[CycleCounts] AS c
            INNER JOIN [inventory].[Warehouses] AS w ON w.[Id] = c.[WarehouseId]
            WHERE (@Status IS NULL OR c.[Status] = @Status)
              AND (@WarehouseId IS NULL OR c.[WarehouseId] = @WarehouseId)
              AND (
                    @Search IS NULL
                    OR c.[CountNumber] LIKE N'%' + @Search + N'%'
                    OR c.[Status] LIKE N'%' + @Search + N'%'
                    OR w.[Name] LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), c.[Id]) LIKE N'%' + @Search + N'%'
                  )
            """;
        string listSql =
            $"""
            SELECT
                c.[Id] AS {nameof(CycleCountMapping.CountRow.Id)},
                c.[CountNumber] AS {nameof(CycleCountMapping.CountRow.CountNumber)},
                c.[WarehouseId] AS {nameof(CycleCountMapping.CountRow.WarehouseId)},
                c.[Status] AS {nameof(CycleCountMapping.CountRow.Status)},
                c.[CountedAtUtc] AS {nameof(CycleCountMapping.CountRow.CountedAtUtc)},
                c.[PostedAtUtc] AS {nameof(CycleCountMapping.CountRow.PostedAtUtc)},
                (SELECT COUNT(*) FROM [inventory].[CycleCountLines] AS l WHERE l.[CycleCountId] = c.[Id])
                    AS {nameof(CycleCountMapping.CountRow.LineCount)},
                c.[RowVersion] AS {nameof(CycleCountMapping.CountRow.RowVersion)},
                w.[Name] AS {nameof(CycleCountMapping.CountRow.WarehouseName)}
            {fromSql}
            ORDER BY c.[CountedAtUtc] DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;
        return (await executor.QueryAsync<CycleCountMapping.CountRow>(QueryConsistency.Eventual, "inventory.GetCycleCountsRows", listSql, new { Status = status, WarehouseId = warehouseId, Search = search, Offset = offset, PageSize = pageSize }, cancellationToken)).ToList();
    }
}
