using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Lots.Commands.ReleaseReturnLot;

internal sealed class ReleaseReturnLotCommandHandler(
    IInventoryLotCommandRepository lots,
    IStockCommandRepository stocks,
    IStockMovementCommandRepository movements,
    IBusinessIdempotencyStore<InventoryWriteModule> operations,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<ReleaseReturnLotCommand>
{
    public async Task<Result> Handle(ReleaseReturnLotCommand request, CancellationToken cancellationToken)
    {
        string inspection = request.InspectionReference.Trim();
        if (inspection.Length == 0)
        {
            return Result.Failure(InventoryLotErrors.InspectionRequired);
        }

        if (!string.Equals(request.InspectionOutcome.Trim(), "sellable", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure(InventoryLotErrors.InspectionNotSellable);
        }

        VersionedBusinessFingerprint fingerprint = BusinessIdempotencyFingerprint.UpgradeDelimitedV1(true,
            [request.LotId, inspection, request.InspectionOutcome],
            ["v1", request.LotId, inspection, request.InspectionOutcome]);
        IdempotencyDecision replay = await InventoryOperationGuard.EvaluateAsync(
            operations,
            "release_return_lot",
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);
        if (replay.Error is not null)
        {
            return Result.Failure(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            return Result.Success();
        }

        Result<byte[]> version = RowVersionParser.Parse(request.RowVersion);
        if (version.IsFailure)
        {
            return Result.Failure(version.Error);
        }

        return await unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            InventoryLot? lot = await lots.GetByIdAsync(request.LotId, ct);
            if (lot is null)
            {
                return Result.Failure(InventoryLotErrors.NotFound(request.LotId));
            }

            if (lot.Status == InventoryLotStatus.Active && lot.QualityReleasedAtUtc is not null)
            {
                return Result.Success();
            }

            if (lot.Status != InventoryLotStatus.Quarantine)
            {
                return Result.Failure(InventoryLotErrors.NotQuarantined);
            }

            DateTime now = clock.UtcNow;
            var today = DateOnly.FromDateTime(now);
            if (lot.ExpiresAt.HasValue && lot.ExpiresAt.Value < today)
            {
                return Result.Failure(InventoryLotErrors.ExpiredCannotRelease);
            }

            Stock? stock = await stocks.GetByProductWarehouseAsync(lot.ProductId, lot.WarehouseId, ct);
            if (stock is null)
            {
                return Result.Failure(InventoryLotErrors.StockMissing);
            }

            if (stock.QuarantinedQuantity < lot.Quantity)
            {
                return Result.Failure(InventoryLotErrors.QuarantineBalanceMismatch);
            }

            IdempotencyDecision claimDecision = await InventoryOperationGuard.ReserveAsync(operations, "release_return_lot", request.IdempotencyKey, fingerprint, ct);
            if (claimDecision.Error is not null)
            {
                return Result.Failure(claimDecision.Error);
            }
            if (claimDecision.ShouldReplay)
            {
                return Result.Success();
            }
            lots.SetOriginalRowVersion(lot, version.Value);
            InventoryLotStatus from = lot.Status;
            Result release = lot.SetQualityState(
                InventoryLotStatus.Active,
                inspection,
                request.ActorUserId,
                now);
            if (release.IsFailure)
            {
                return release;
            }

            Result sync = LotQualityStockSync.Apply(
                lot,
                from,
                InventoryLotStatus.Active,
                stock,
                movements,
                "release",
                $"return-lot:{lot.Id:N}:quality-release",
                lot.Id,
                now);
            if (sync.IsFailure)
            {
                return sync;
            }

            Result claim = InventoryOperationGuard.Complete(operations, claimDecision, request.LotId, now);
            if (claim.IsFailure)
            {
                return Result.Failure(claim.Error);
            }

            return Result.Success();
        },
        InventoryErrors.ConcurrencyConflict,
        InventoryErrors.IdempotencyConflict,
        cancellationToken);
    }
}
