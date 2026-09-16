using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Domain;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;
using System.Data.Common;
using Dapper;

namespace OrderPro.Modules.Inventory.Application.Maintenance;

public sealed record InventoryDiscrepancyResponse(
    Guid ProductId,
    Guid WarehouseId,
    decimal StockQuantity,
    decimal LotQuantity,
    decimal Difference);

public sealed record GetInventoryDiscrepanciesQuery() : IQuery<IReadOnlyList<InventoryDiscrepancyResponse>>;

internal sealed class GetInventoryDiscrepanciesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetInventoryDiscrepanciesQuery, IReadOnlyList<InventoryDiscrepancyResponse>>
{
    public async Task<Result<IReadOnlyList<InventoryDiscrepancyResponse>>> Handle(
        GetInventoryDiscrepanciesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                s.ProductId,
                s.WarehouseId,
                s.OnHandQuantity AS StockQuantity,
                ISNULL(l.LotQuantity, 0) AS LotQuantity,
                s.OnHandQuantity - ISNULL(l.LotQuantity, 0) AS Difference
            FROM [inventory].Stocks AS s
            LEFT JOIN (
                SELECT ProductId, WarehouseId, SUM(Quantity) AS LotQuantity
                FROM [inventory].InventoryLots
                GROUP BY ProductId, WarehouseId
            ) AS l ON l.ProductId = s.ProductId AND l.WarehouseId = s.WarehouseId
            WHERE s.OnHandQuantity - ISNULL(l.LotQuantity, 0) <> 0;
            """;

        List<InventoryDiscrepancyResponse> rows =
            (await connection.QueryAsync<InventoryDiscrepancyResponse>(sql)).AsList();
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
                if (allocationRows.Count == 0 || allocationRows.Sum(x => x.Quantity) != reservation.Quantity)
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
            return new MaintenanceCountResponse(rows.Count, false);
        }

        foreach (InventoryLot lot in rows)
        {
            Result quality = lot.SetQualityState(
                InventoryLotStatus.Expired,
                "automatic expiry quarantine",
                SystemActor,
                now);
            if (quality.IsFailure)
            {
                return Result.Failure<MaintenanceCountResponse>(quality.Error);
            }
        }

        Result save = await unitOfWork.SaveAsync(
            InventoryErrors.ConcurrencyConflict,
            InventoryErrors.IdempotencyConflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<MaintenanceCountResponse>(save.Error)
            : new MaintenanceCountResponse(rows.Count, true);
    }
}
