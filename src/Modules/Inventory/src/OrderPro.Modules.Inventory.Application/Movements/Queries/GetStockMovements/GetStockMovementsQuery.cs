using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Inventory.Application.Movements.Queries.GetStockMovements;

public sealed record StockMovementResponse(
    Guid Id,
    Guid StockId,
    decimal Quantity,
    string MovementType,
    string IdempotencyKey,
    Guid CorrelationId,
    decimal BalanceAfter,
    DateTime CreatedAtUtc);

public sealed record GetStockMovementsQuery(Guid? StockId, int? Limit) : IQuery<IReadOnlyList<StockMovementResponse>>;

internal sealed class GetStockMovementsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetStockMovementsQuery, IReadOnlyList<StockMovementResponse>>
{
    public async Task<Result<IReadOnlyList<StockMovementResponse>>> Handle(
        GetStockMovementsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        var parameters = new { request.StockId, Limit = InventoryLimit.Clamp(request.Limit) };
        List<StockMovementResponse> rows = (await connection.QueryAsync<StockMovementResponse>(
            """
            SELECT TOP (@Limit)
                m.Id, m.StockId, m.Quantity, m.MovementType, m.IdempotencyKey, m.CorrelationId,
                m.BalanceAfter, m.CreatedAtUtc
            FROM [inventory].StockMovements AS m
            WHERE (@StockId IS NULL OR m.StockId = @StockId)
            ORDER BY m.CreatedAtUtc DESC;
            """,
            parameters)).AsList();

        return rows;
    }
}

public sealed record InventoryOperationItemResponse(
    Guid Id, string Operation, string IdempotencyKey, Guid ResourceId, DateTime CreatedAtUtc);

public sealed record GetInventoryOperationsQuery(int? Limit) : IQuery<IReadOnlyList<InventoryOperationItemResponse>>;

internal sealed class GetInventoryOperationsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetInventoryOperationsQuery, IReadOnlyList<InventoryOperationItemResponse>>
{
    public async Task<Result<IReadOnlyList<InventoryOperationItemResponse>>> Handle(
        GetInventoryOperationsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        List<InventoryOperationItemResponse> rows =
            (await connection.QueryAsync<InventoryOperationItemResponse>(
                """
                SELECT TOP (@Limit) o.Id, o.Operation, o.IdempotencyKey, o.ResourceId, o.CreatedAtUtc
                FROM [inventory].InventoryOperations AS o
                ORDER BY o.CreatedAtUtc DESC;
                """,
                new { Limit = InventoryLimit.Clamp(request.Limit) })).AsList();

        return rows;
    }
}
