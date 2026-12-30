using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouse;
using OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouses;
using OrderPro.Modules.Inventory.Application.Warehouses.Queries.SearchWarehouses;
using OrderPro.Modules.Inventory.Domain.Warehouses;
using OrderPro.Modules.Pricing.PublicApi;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Inventory.Application.Warehouses.Queries;
using OrderPro.Modules.Inventory.Infrastructure.Stocks.Queries;

namespace OrderPro.Modules.Inventory.Infrastructure.Warehouses.Queries;

internal sealed class WarehousesQueryRepository(IDapperQueryExecutor<InventoryQueryModule> executor) : IWarehousesQueryRepository
{
    public Task<GetWarehouseQueryHandler.WarehouseDetailRow?> GetWarehouseAsync(Guid warehouseId, CancellationToken cancellationToken)
    {
        string sql =
            $"""
            SELECT
                w.Id AS {nameof(GetWarehouseQueryHandler.WarehouseDetailRow.Id)},
                w.Name AS {nameof(GetWarehouseQueryHandler.WarehouseDetailRow.Name)},
                w.Code AS {nameof(GetWarehouseQueryHandler.WarehouseDetailRow.Code)},
                w.IsActive AS {nameof(GetWarehouseQueryHandler.WarehouseDetailRow.IsActive)},
                CASE
                    WHEN w.VendorBranchId IS NULL
                        OR w.VendorBranchId = CONVERT(uniqueidentifier, '00000000-0000-0000-0000-000000000000')
                    THEN NULL
                    ELSE w.VendorBranchId
                END AS {nameof(GetWarehouseQueryHandler.WarehouseDetailRow.VendorBranchId)}
            FROM [inventory].Warehouses AS w
            WHERE w.Id = @WarehouseId;
            """;
        return executor.QuerySingleOrDefaultAsync<GetWarehouseQueryHandler.WarehouseDetailRow>(QueryConsistency.Eventual, "inventory.GetWarehouse", sql, new { WarehouseId = warehouseId }, cancellationToken);
    }

    public Task<int> GetWarehousesCountAsync(string? search, int hasBranchMatch, IReadOnlyCollection<Guid> branchIds, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [inventory].Warehouses AS w
            WHERE (
                @Search IS NULL
                OR LOWER(w.Name) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(w.Code) LIKE N'%' + LOWER(@Search) + N'%'
                OR CONVERT(nvarchar(36), w.Id) LIKE N'%' + @Search + N'%'
                OR (@HasBranchMatch = 1 AND w.VendorBranchId IN @BranchIds)
            )
            """;
        return executor.ExecuteScalarAsync<int>(QueryConsistency.Eventual, "inventory.GetWarehousesCount", $"SELECT COUNT(*) {baseSql};", new { Search = search, HasBranchMatch = hasBranchMatch, BranchIds = branchIds }, cancellationToken);
    }

    public async Task<List<GetWarehousesQueryHandler.WarehouseListRow>> GetWarehousesRowsAsync(string? search, int hasBranchMatch, IReadOnlyCollection<Guid> branchIds, int offset, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [inventory].Warehouses AS w
            WHERE (
                @Search IS NULL
                OR LOWER(w.Name) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(w.Code) LIKE N'%' + LOWER(@Search) + N'%'
                OR CONVERT(nvarchar(36), w.Id) LIKE N'%' + @Search + N'%'
                OR (@HasBranchMatch = 1 AND w.VendorBranchId IN @BranchIds)
            )
            """;
        string dataSql =
            $"""
            SELECT
                w.[Id] AS {nameof(GetWarehousesQueryHandler.WarehouseListRow.Id)},
                w.[Name] AS {nameof(GetWarehousesQueryHandler.WarehouseListRow.Name)},
                w.[Code] AS {nameof(GetWarehousesQueryHandler.WarehouseListRow.Code)},
                w.[IsActive] AS {nameof(GetWarehousesQueryHandler.WarehouseListRow.IsActive)},
                CASE
                    WHEN w.[VendorBranchId] IS NULL
                        OR w.[VendorBranchId] = CONVERT(uniqueidentifier, '00000000-0000-0000-0000-000000000000')
                    THEN NULL
                    ELSE w.[VendorBranchId]
                END AS {nameof(GetWarehousesQueryHandler.WarehouseListRow.VendorBranchId)}
            {baseSql}
            ORDER BY w.[Code] ASC, w.[Id] ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;
        return (await executor.QueryAsync<GetWarehousesQueryHandler.WarehouseListRow>(QueryConsistency.Eventual, "inventory.GetWarehousesRows", dataSql, new { Search = search, HasBranchMatch = hasBranchMatch, BranchIds = branchIds, Offset = offset, PageSize = pageSize }, cancellationToken)).ToList();
    }

    public async Task<List<SearchWarehousesQueryHandler.WarehouseRow>> SearchWarehousesAsync(string? search, string? cursorName, Guid? cursorId, int take, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                w.[Id],
                w.[Name]
            FROM [inventory].Warehouses AS w
            WHERE w.[IsActive] = 1
              AND (
                    @Search IS NULL
                    OR LOWER(w.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(w.[Code]) LIKE N'%' + LOWER(@Search) + N'%'
                  )
              AND (
                    @CursorName IS NULL
                    OR w.[Name] > @CursorName
                    OR (
                        w.[Name] = @CursorName
                        AND w.[Id] > @CursorId
                    )
                  )
            ORDER BY
                w.[Name] ASC,
                w.[Id] ASC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;
        return (await executor.QueryAsync<SearchWarehousesQueryHandler.WarehouseRow>(QueryConsistency.Eventual, "inventory.SearchWarehouses", sql, new { Search = search, CursorName = cursorName, CursorId = cursorId, Take = take }, cancellationToken)).ToList();
    }
}
