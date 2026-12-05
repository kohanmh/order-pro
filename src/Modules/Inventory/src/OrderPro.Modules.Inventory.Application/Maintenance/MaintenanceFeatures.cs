using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Domain;
using OrderPro.Modules.Inventory.Application.Lots;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;
using System.Data.Common;
using Dapper;

namespace OrderPro.Modules.Inventory.Application.Maintenance;

public sealed record InventoryDiscrepancyResponse(
    Guid? StockId,
    Guid ProductId,
    Guid WarehouseId,
    decimal? StockQuantity,
    decimal LotQuantity,
    decimal Difference,
    decimal? StockReserved,
    decimal LotReserved,
    decimal? StockQuarantined,
    decimal LotQuarantined,
    int ActiveExpiredLots,
    string? Reason);

public sealed record GetInventoryDiscrepanciesQuery() : IQuery<IReadOnlyList<InventoryDiscrepancyResponse>>;

internal sealed class GetInventoryDiscrepanciesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider clock)
    : IQueryHandler<GetInventoryDiscrepanciesQuery, IReadOnlyList<InventoryDiscrepancyResponse>>
{
    public async Task<Result<IReadOnlyList<InventoryDiscrepancyResponse>>> Handle(
        GetInventoryDiscrepanciesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        var today = DateOnly.FromDateTime(clock.UtcNow);
        const string sql =
            """
            WITH LotTotals AS (
                SELECT
                    ProductId,
                    WarehouseId,
                    SUM(Quantity) AS LotQuantity,
                    SUM(ReservedQuantity) AS LotReserved,
                    SUM(CASE WHEN Status <> N'Active' THEN Quantity ELSE 0 END) AS LotQuarantined,
                    SUM(CASE WHEN Status = N'Active' AND ExpiresAt IS NOT NULL AND ExpiresAt < @Today THEN 1 ELSE 0 END) AS ActiveExpiredLots
                FROM [inventory].InventoryLots
                GROUP BY ProductId, WarehouseId
            )
            SELECT
                s.Id AS StockId,
                s.ProductId,
                s.WarehouseId,
                s.OnHandQuantity AS StockQuantity,
                ISNULL(l.LotQuantity, 0) AS LotQuantity,
                s.OnHandQuantity - ISNULL(l.LotQuantity, 0) AS Difference,
                s.ReservedQuantity AS StockReserved,
                ISNULL(l.LotReserved, 0) AS LotReserved,
                s.QuarantinedQuantity AS StockQuarantined,
                ISNULL(l.LotQuarantined, 0) AS LotQuarantined,
                ISNULL(l.ActiveExpiredLots, 0) AS ActiveExpiredLots,
                CAST(NULL AS nvarchar(80)) AS Reason
            FROM [inventory].Stocks AS s
            LEFT JOIN LotTotals AS l ON l.ProductId = s.ProductId AND l.WarehouseId = s.WarehouseId
            WHERE s.OnHandQuantity <> ISNULL(l.LotQuantity, 0)
               OR s.ReservedQuantity <> ISNULL(l.LotReserved, 0)
               OR s.QuarantinedQuantity <> ISNULL(l.LotQuarantined, 0)
               OR ISNULL(l.ActiveExpiredLots, 0) > 0
            UNION ALL
            SELECT
                CAST(NULL AS uniqueidentifier) AS StockId,
                l.ProductId,
                l.WarehouseId,
                CAST(NULL AS decimal(12,2)) AS StockQuantity,
                l.LotQuantity,
                0 - l.LotQuantity AS Difference,
                CAST(NULL AS decimal(12,2)) AS StockReserved,
                l.LotReserved,
                CAST(NULL AS decimal(12,2)) AS StockQuarantined,
                l.LotQuarantined,
                l.ActiveExpiredLots,
                N'orphan_lots_without_stock' AS Reason
            FROM LotTotals AS l
            WHERE NOT EXISTS (
                SELECT 1
                FROM [inventory].Stocks AS s
                WHERE s.ProductId = l.ProductId AND s.WarehouseId = l.WarehouseId);
            """;

        List<InventoryDiscrepancyResponse> rows =
            (await connection.QueryAsync<InventoryDiscrepancyResponse>(new CommandDefinition(sql, new { Today = today }, cancellationToken: cancellationToken))).AsList();
        return rows;
    }
}

public sealed record MaintenanceCountResponse(int Count, bool Applied);

public sealed record ExpireReservationsMaintenanceCommand(bool Apply, int? Limit) : ICommand<MaintenanceCountResponse>;

internal sealed class ExpireReservationsMaintenanceCommandValidator : AbstractValidator<ExpireReservationsMaintenanceCommand>
{
    public ExpireReservationsMaintenanceCommandValidator()
    {
        RuleFor(x => x.Limit).GreaterThan(0).When(x => x.Limit.HasValue);
    }
}

internal sealed class ExpireReservationsMaintenanceCommandHandler(
    IStockRepository stocks,
    IInventoryLotRepository lots,
    IStockReservationRepository reservations,
    IStockReservationLotAllocationRepository allocations,
    IStockMovementRepository movements,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<ExpireReservationsMaintenanceCommand, MaintenanceCountResponse>
{
    public async Task<Result<MaintenanceCountResponse>> Handle(
        ExpireReservationsMaintenanceCommand request,
        CancellationToken cancellationToken)
    {
        DateTime now = clock.UtcNow;
        int limit = Math.Clamp(request.Limit ?? 500, 1, 5000);
        IReadOnlyList<StockReservation> rows = await reservations.GetExpiredActiveAsync(now, limit, cancellationToken);
        if (!request.Apply)
        {
            return new MaintenanceCountResponse(rows.Count, false);
        }

        return await unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            IReadOnlyList<StockReservation> toExpire =
                await reservations.GetExpiredActiveAsync(now, limit, ct);
            foreach (StockReservation reservation in toExpire)
            {
                Stock? stock = await stocks.GetAsync(reservation.StockId, ct);
                if (stock is null)
                {
                    return Result.Failure<MaintenanceCountResponse>(StockErrors.NotFound(reservation.StockId));
                }

                Result release = stock.Release(reservation.Quantity, now);
                if (release.IsFailure)
                {
                    return Result.Failure<MaintenanceCountResponse>(release.Error);
                }

                Result expired = reservation.Release(true);
                if (expired.IsFailure)
                {
                    return Result.Failure<MaintenanceCountResponse>(expired.Error);
                }

                IReadOnlyList<StockReservationLotAllocation> allocationRows =
                    await allocations.GetByReservationAsync(reservation.Id, ct);
                if (allocationRows.Count > 0
                    && allocationRows.Sum(x => x.Quantity) != reservation.Quantity)
                {
                    return Result.Failure<MaintenanceCountResponse>(StockErrors.ReservationLotAllocationIncomplete);
                }

                foreach (StockReservationLotAllocation allocation in allocationRows)
                {
                    InventoryLot? lot = await lots.GetAsync(allocation.LotId, ct);
                    if (lot is null)
                    {
                        return Result.Failure<MaintenanceCountResponse>(InventoryLotErrors.NotFound(allocation.LotId));
                    }

                    Result lotRelease = lot.Release(allocation.Quantity, now);
                    if (lotRelease.IsFailure)
                    {
                        return Result.Failure<MaintenanceCountResponse>(lotRelease.Error);
                    }

                    Result allocationRelease = allocation.Release(true);
                    if (allocationRelease.IsFailure)
                    {
                        return Result.Failure<MaintenanceCountResponse>(allocationRelease.Error);
                    }
                }

                Result<StockMovement> movement = StockMovement.Create(
                    stock,
                    reservation.Quantity,
                    "reservation_expire",
                    $"expire:{reservation.Id:N}",
                    reservation.OrderItemId,
                    now);

                if (movement.IsFailure)
                {
                    return Result.Failure<MaintenanceCountResponse>(movement.Error);
                }

                movements.Insert(movement.Value);
            }

            return new MaintenanceCountResponse(toExpire.Count, true);
        },
        InventoryErrors.ConcurrencyConflict,
        InventoryErrors.IdempotencyConflict,
        cancellationToken);
    }
}

public sealed record QuarantineExpiredLotsCommand(bool Apply, int? Limit) : ICommand<MaintenanceCountResponse>;

internal sealed class QuarantineExpiredLotsCommandValidator : AbstractValidator<QuarantineExpiredLotsCommand>
{
    public QuarantineExpiredLotsCommandValidator()
    {
        RuleFor(x => x.Limit).GreaterThan(0).When(x => x.Limit.HasValue);
    }
}

internal sealed class QuarantineExpiredLotsCommandHandler(
    IInventoryLotRepository lots,
    IStockRepository stocks,
    IStockMovementRepository movements,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<QuarantineExpiredLotsCommand, MaintenanceCountResponse>
{
    private static readonly Guid SystemActor = Guid.Parse("00000000-0000-0000-0000-000000000001");

    public async Task<Result<MaintenanceCountResponse>> Handle(
        QuarantineExpiredLotsCommand request,
        CancellationToken cancellationToken)
    {
        DateTime now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now);
        int limit = Math.Clamp(request.Limit ?? 500, 1, 5000);
        IReadOnlyList<InventoryLot> rows = await lots.GetExpiredActiveAsync(today, limit, cancellationToken);
        if (!request.Apply)
        {
            return new MaintenanceCountResponse(rows.Count(lot => lot.ReservedQuantity == 0), false);
        }

        return await unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            IReadOnlyList<InventoryLot> expired = await lots.GetExpiredActiveAsync(today, limit, ct);
            int count = 0;
            foreach (InventoryLot lot in expired)
            {
                if (lot.Status != InventoryLotStatus.Active || lot.ReservedQuantity > 0)
                {
                    continue;
                }

                Stock? stock = await stocks.GetByProductWarehouseAsync(lot.ProductId, lot.WarehouseId, ct);
                if (stock is null)
                {
                    continue;
                }

                InventoryLotStatus from = lot.Status;
                Result quality = lot.SetQualityState(
                    InventoryLotStatus.Expired,
                    "automatic expiry quarantine",
                    SystemActor,
                    now);
                if (quality.IsFailure)
                {
                    continue;
                }

                Result sync = LotQualityStockSync.Apply(
                    lot,
                    from,
                    InventoryLotStatus.Expired,
                    stock,
                    movements,
                    "damage",
                    $"lot:{lot.Id:N}:expired",
                    lot.Id,
                    now);
                if (sync.IsFailure)
                {
                    continue;
                }

                count++;
            }

            return Result.Success(new MaintenanceCountResponse(count, true));
        },
        InventoryErrors.ConcurrencyConflict,
        InventoryErrors.IdempotencyConflict,
        cancellationToken);
    }
}
