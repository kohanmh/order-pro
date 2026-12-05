using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Catalog;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;

namespace OrderPro.Modules.Inventory.Application.Movements.Queries.GetStockMovements;

public sealed record StockMovementResponse(
    Guid Id,
    Guid StockId,
    Guid ProductId,
    Guid WarehouseId,
    string ProductName,
    string WarehouseName,
    decimal Quantity,
    string MovementType,
    string Direction,
    string IdempotencyKey,
    Guid CorrelationId,
    decimal BalanceAfter,
    DateTime CreatedAtUtc);

public sealed record GetStockMovementsQuery(
    int Page,
    int PageSize,
    Guid? StockId,
    Guid? ProductId,
    Guid? WarehouseId,
    string? MovementType,
    DateTime? FromUtc,
    DateTime? ToUtc) : IQuery<PaginatedResult<StockMovementResponse>>;

internal sealed class GetStockMovementsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogClient catalog)
    : IQueryHandler<GetStockMovementsQuery, PaginatedResult<StockMovementResponse>>
{
    public async Task<Result<PaginatedResult<StockMovementResponse>>> Handle(
        GetStockMovementsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, "");
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        var filter = new
        {
            request.StockId,
            request.ProductId,
            request.WarehouseId,
            request.MovementType,
            request.FromUtc,
            request.ToUtc
        };
        const string fromSql =
            """
            FROM [inventory].StockMovements AS m
            INNER JOIN [inventory].Stocks AS s ON s.Id = m.StockId
            INNER JOIN [inventory].Warehouses AS w ON w.Id = s.WarehouseId
            WHERE (@StockId IS NULL OR m.StockId = @StockId)
              AND (@ProductId IS NULL OR s.ProductId = @ProductId)
              AND (@WarehouseId IS NULL OR s.WarehouseId = @WarehouseId)
              AND (@MovementType IS NULL OR m.MovementType = @MovementType)
              AND (@FromUtc IS NULL OR m.CreatedAtUtc >= @FromUtc)
              AND (@ToUtc IS NULL OR m.CreatedAtUtc <= @ToUtc)
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(*) {fromSql}", filter, cancellationToken: cancellationToken));
        List<MovementRow> rows = (await connection.QueryAsync<MovementRow>(new CommandDefinition(
            $"""
            SELECT
                m.Id, m.StockId, s.ProductId, s.WarehouseId, w.Name AS WarehouseName,
                m.Quantity, m.MovementType, m.IdempotencyKey, m.CorrelationId,
                m.BalanceAfter, m.CreatedAtUtc
            {fromSql}
            ORDER BY m.CreatedAtUtc DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """,
            new
            {
                request.StockId,
                request.ProductId,
                request.WarehouseId,
                request.MovementType,
                request.FromUtc,
                request.ToUtc,
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            }, cancellationToken: cancellationToken))).AsList();

        IReadOnlyDictionary<Guid, ProductLookupDto> products = await GetStocksQueryHandler.LoadProductsAsync(
            catalog,
            rows.Select(row => row.ProductId),
            cancellationToken);

        var items = rows.Select(row =>
        {
            products.TryGetValue(row.ProductId, out ProductLookupDto? product);
            return new StockMovementResponse(
                row.Id,
                row.StockId,
                row.ProductId,
                row.WarehouseId,
                product?.Name ?? string.Empty,
                row.WarehouseName,
                row.Quantity,
                row.MovementType,
                Direction(row.MovementType),
                row.IdempotencyKey,
                row.CorrelationId,
                row.BalanceAfter,
                row.CreatedAtUtc);
        }).ToList();

        return new PaginatedResult<StockMovementResponse>(items, page, pageSize, totalCount);
    }

    private static string Direction(string movementType) => movementType switch
    {
        "receipt" or "transfer_in" or "release" or "route_settlement" => "in",
        "transfer_out" or "issue" or "damage" or "route_settlement_damaged" => "out",
        _ => "neutral"
    };

    private sealed record MovementRow(
        Guid Id,
        Guid StockId,
        Guid ProductId,
        Guid WarehouseId,
        string WarehouseName,
        decimal Quantity,
        string MovementType,
        string IdempotencyKey,
        Guid CorrelationId,
        decimal BalanceAfter,
        DateTime CreatedAtUtc);
}

public sealed record InventoryOperationItemResponse(
    Guid Id, string Operation, string IdempotencyKey, Guid ResourceId, DateTime CreatedAtUtc);

public sealed record GetInventoryOperationsQuery(int Page, int PageSize)
    : IQuery<PaginatedResult<InventoryOperationItemResponse>>;

internal sealed class GetInventoryOperationsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetInventoryOperationsQuery, PaginatedResult<InventoryOperationItemResponse>>
{
    public async Task<Result<PaginatedResult<InventoryOperationItemResponse>>> Handle(
        GetInventoryOperationsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, "");
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM [inventory].InventoryOperations;", cancellationToken: cancellationToken));
        List<InventoryOperationItemResponse> rows =
            (await connection.QueryAsync<InventoryOperationItemResponse>(new CommandDefinition(
                """
                SELECT o.Id, o.Operation, o.IdempotencyKey, o.ResourceId, o.CreatedAtUtc
                FROM [inventory].InventoryOperations AS o
                ORDER BY o.CreatedAtUtc DESC
                OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
                """,
                new { Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken: cancellationToken))).AsList();

        return new PaginatedResult<InventoryOperationItemResponse>(rows, page, pageSize, totalCount);
    }
}
