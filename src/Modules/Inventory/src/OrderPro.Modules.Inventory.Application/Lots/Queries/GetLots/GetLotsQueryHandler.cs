using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Inventory.Application.Lots.Queries.GetLots;

internal sealed class GetLotsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogApi catalog)
    : IQueryHandler<GetLotsQuery, PaginatedResult<InventoryLotResponse>>
{
    public async Task<Result<PaginatedResult<InventoryLotResponse>>> Handle(
        GetLotsQuery request,
        CancellationToken cancellationToken)
    {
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
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasProductMatch = matchedProductIds.Length > 0;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [inventory].InventoryLots AS l
            LEFT JOIN [inventory].Warehouses AS w ON w.Id = l.WarehouseId
            WHERE (@WarehouseId IS NULL OR l.WarehouseId = @WarehouseId)
              AND (@ProductId IS NULL OR l.ProductId = @ProductId)
              AND (@Status IS NULL OR l.Status = @Status)
              AND (@ExpiresFromUtc IS NULL OR l.ExpiresAt >= @ExpiresFromUtc)
              AND (@ExpiresToUtc IS NULL OR l.ExpiresAt < DATEADD(day, 1, @ExpiresToUtc))
              AND (
                    @Search IS NULL
                    OR l.LotNumber LIKE N'%' + @Search + N'%'
                    OR l.Status LIKE N'%' + @Search + N'%'
                    OR ISNULL(w.Name, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(l.SupplierReference, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(l.QuarantineReason, N'') LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), l.Id) LIKE N'%' + @Search + N'%'
                    OR (@HasProductMatch = 1 AND l.ProductId IN @ProductIds)
                  )
            """;

        var filter = new
        {
            request.WarehouseId,
            request.ProductId,
            request.Status,
            request.ExpiresFromUtc,
            request.ExpiresToUtc,
            Search = search,
            HasProductMatch = hasProductMatch ? 1 : 0,
            ProductIds = hasProductMatch ? matchedProductIds : [Guid.Empty]
        };

        string countSql = $"SELECT COUNT(*) {baseSql};";
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            countSql,
            filter,
            cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                l.[Id] AS {nameof(InventoryLotMapping.LotRow.Id)}, 
                l.[ProductId] AS {nameof(InventoryLotMapping.LotRow.ProductId)}, 
                l.[WarehouseId] AS {nameof(InventoryLotMapping.LotRow.WarehouseId)}, 
                l.[LotNumber] AS {nameof(InventoryLotMapping.LotRow.LotNumber)}, 
                l.[ManufacturedAt] AS {nameof(InventoryLotMapping.LotRow.ManufacturedAt)}, 
                l.[ExpiresAt] AS {nameof(InventoryLotMapping.LotRow.ExpiresAt)},
                l.[Quantity] AS {nameof(InventoryLotMapping.LotRow.Quantity)}, 
                l.[ReservedQuantity] AS {nameof(InventoryLotMapping.LotRow.ReservedQuantity)},
                CASE 
                    WHEN l.[Quantity] - l.[ReservedQuantity] < 0 THEN CAST(0 AS decimal(12,2))
                    ELSE l.[Quantity] - l.[ReservedQuantity] 
                END AS {nameof(InventoryLotMapping.LotRow.AvailableQuantity)},
                l.[UnitCost] AS {nameof(InventoryLotMapping.LotRow.UnitCost)}, 
                l.[Status] AS {nameof(InventoryLotMapping.LotRow.Status)}, 
                l.[SupplierReference] AS {nameof(InventoryLotMapping.LotRow.SupplierReference)}, 
                l.[QuarantineReason] AS {nameof(InventoryLotMapping.LotRow.QuarantineReason)}, 
                l.[RowVersion] AS {nameof(InventoryLotMapping.LotRow.RowVersion)},
                w.[Name] AS {nameof(InventoryLotMapping.LotRow.WarehouseName)}
            {baseSql}
            ORDER BY l.[ExpiresAt], l.[ReceivedAtUtc], l.[Id]
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<InventoryLotMapping.LotRow> rows = (await connection.QueryAsync<InventoryLotMapping.LotRow>(new CommandDefinition(dataSql, new
        {
            filter.WarehouseId,
            filter.ProductId,
            filter.Status,
            filter.ExpiresFromUtc,
            filter.ExpiresToUtc,
            filter.Search,
            filter.HasProductMatch,
            filter.ProductIds,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        }, cancellationToken: cancellationToken))).AsList();

        IReadOnlyDictionary<Guid, string> productNames = await InventoryLotMapping.LoadProductNamesAsync(
            catalog,
            rows.Select(row => row.ProductId),
            cancellationToken);

        var items = rows.Select(row => InventoryLotMapping.Map(row, productNames)).ToList();
        return new PaginatedResult<InventoryLotResponse>(items, page, pageSize, totalCount);
    }
}
