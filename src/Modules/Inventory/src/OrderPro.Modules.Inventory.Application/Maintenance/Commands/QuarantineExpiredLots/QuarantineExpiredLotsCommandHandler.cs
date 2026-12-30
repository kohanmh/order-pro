using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Lots;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Maintenance.Commands.QuarantineExpiredLots;

internal sealed class QuarantineExpiredLotsCommandHandler(
    IInventoryLotCommandRepository lots,
    IStockCommandRepository stocks,
    IStockMovementCommandRepository movements,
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
