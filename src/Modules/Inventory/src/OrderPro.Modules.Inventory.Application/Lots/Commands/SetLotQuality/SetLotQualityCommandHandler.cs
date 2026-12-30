using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Application.Lots.Queries.GetLots;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Lots.Commands.SetLotQuality;

internal sealed class SetLotQualityCommandHandler(
    IInventoryLotCommandRepository lots,
    IStockCommandRepository stocks,
    IStockMovementCommandRepository movements,
    IWarehouseCommandRepository warehouses,
    IBusinessIdempotencyStore<InventoryWriteModule> operations,
    ICatalogProductDirectoryApi catalog,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<SetLotQualityCommand, InventoryLotResponse>
{
    public async Task<Result<InventoryLotResponse>> Handle(SetLotQualityCommand request, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse(request.Status, true, out InventoryLotStatus status))
        {
            return Result.Failure<InventoryLotResponse>(InventoryLotErrors.InvalidStatus);
        }

        VersionedBusinessFingerprint fingerprint = BusinessIdempotencyFingerprint.UpgradeDelimitedV1(true, request.LotId, status.ToString(), request.Reason);
        IdempotencyDecision replay = await InventoryOperationGuard.EvaluateAsync(
            operations,
            "lot_quality",
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);

        if (replay.Error is not null)
        {
            return Result.Failure<InventoryLotResponse>(replay.Error);
        }

        InventoryLot? lot = await lots.GetByIdAsync(request.LotId, cancellationToken);
        if (lot is null)
        {
            return Result.Failure<InventoryLotResponse>(InventoryLotErrors.NotFound(request.LotId));
        }

        if (replay.ShouldReplay)
        {
            return await InventoryLotMapping.MapAsync(lot, warehouses, catalog, cancellationToken);
        }

        Result<byte[]> version = RowVersionParser.Parse(request.RowVersion);
        if (version.IsFailure)
        {
            return Result.Failure<InventoryLotResponse>(version.Error);
        }

        return await unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            IdempotencyDecision claimDecision = await InventoryOperationGuard.ReserveAsync(operations, "lot_quality", request.IdempotencyKey, fingerprint, ct);
            if (claimDecision.Error is not null)
            {
                return Result.Failure<InventoryLotResponse>(claimDecision.Error);
            }
            InventoryLot? locked = await lots.GetByIdAsync(request.LotId, ct);
            if (locked is null)
            {
                return Result.Failure<InventoryLotResponse>(InventoryLotErrors.NotFound(request.LotId));
            }

            if (claimDecision.ShouldReplay)
            {
                return await InventoryLotMapping.MapAsync(locked, warehouses, catalog, ct);
            }
            lots.SetOriginalRowVersion(locked, version.Value);
            DateTime now = clock.UtcNow;
            InventoryLotStatus from = locked.Status;
            Result quality = locked.SetQualityState(status, request.Reason, request.ActorUserId, now);
            if (quality.IsFailure)
            {
                return Result.Failure<InventoryLotResponse>(quality.Error);
            }

            if (from != status)
            {
                Stock? stock = await stocks.GetByProductWarehouseAsync(locked.ProductId, locked.WarehouseId, ct);
                if (stock is null)
                {
                    return Result.Failure<InventoryLotResponse>(InventoryLotErrors.StockMissing);
                }

                Result sync = LotQualityStockSync.Apply(
                    locked,
                    from,
                    status,
                    stock,
                    movements,
                    MovementType(status),
                    request.IdempotencyKey,
                    request.LotId,
                    now);
                if (sync.IsFailure)
                {
                    return Result.Failure<InventoryLotResponse>(sync.Error);
                }
            }

            Result claim = InventoryOperationGuard.Complete(operations, claimDecision, request.LotId, now);

            if (claim.IsFailure)
            {
                return Result.Failure<InventoryLotResponse>(claim.Error);
            }

            return await InventoryLotMapping.MapAsync(locked, warehouses, catalog, ct);
        },
        InventoryErrors.ConcurrencyConflict,
        InventoryErrors.IdempotencyConflict,
        cancellationToken);
    }

    private static string MovementType(InventoryLotStatus status) => status switch
    {
        InventoryLotStatus.Active => "release",
        InventoryLotStatus.Expired => "damage",
        _ => "lot_quality"
    };
}
