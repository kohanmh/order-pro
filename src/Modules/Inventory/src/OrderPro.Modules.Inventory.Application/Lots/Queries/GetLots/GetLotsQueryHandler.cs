using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Catalog;

namespace OrderPro.Modules.Inventory.Application.Lots.Queries.GetLots;

internal sealed class GetLotsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogClient catalog)
    : IQueryHandler<GetLotsQuery, PaginatedResult<InventoryLotResponse>>
{
    public async Task<Result<PaginatedResult<InventoryLotResponse>>> Handle(
        GetLotsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, string.Empty);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [inventory].InventoryLots AS l
            LEFT JOIN [inventory].Warehouses AS w ON w.Id = l.WarehouseId
            WHERE (@WarehouseId IS NULL OR l.WarehouseId = @WarehouseId)
              AND (@ProductId IS NULL OR l.ProductId = @ProductId)
              AND (@Status IS NULL OR l.Status = @Status)
            """;

        string countSql = $"SELECT COUNT(*) {baseSql};";
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(countSql, new
        {
            request.WarehouseId,
            request.ProductId,
            request.Status
        }, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                l.[Id], l.[ProductId], l.[WarehouseId], l.[LotNumber], l.[ManufacturedAt], l.[ExpiresAt],
                l.[Quantity], l.[ReservedQuantity],
                CASE WHEN l.[Quantity] - l.[ReservedQuantity] < 0 THEN CAST(0 AS decimal(12,2))
                     ELSE l.[Quantity] - l.[ReservedQuantity] END AS AvailableQuantity,
                l.[UnitCost], l.[Status], l.[SupplierReference], l.[QuarantineReason], l.[RowVersion],
                w.[Name] AS WarehouseName
            {baseSql}
            ORDER BY l.ExpiresAt, l.ReceivedAtUtc, l.Id
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<InventoryLotMapping.LotRow> rows = (await connection.QueryAsync<InventoryLotMapping.LotRow>(new CommandDefinition(dataSql, new
        {
            request.WarehouseId,
            request.ProductId,
            request.Status,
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
