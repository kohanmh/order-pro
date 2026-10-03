using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Catalog;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Application.Lots.Queries.GetLots;
using OrderPro.Modules.Inventory.Domain;
using OrderPro.Modules.Inventory.Domain.Documents;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Lots.Commands.SetLotQuality;

internal sealed class SetLotQualityCommandHandler(
    IInventoryLotRepository lots,
    IWarehouseRepository warehouses,
    IInventoryOperationRepository operations,
    ICatalogClient catalog,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<SetLotQualityCommand, InventoryLotResponse>
{
    public async Task<Result<InventoryLotResponse>> Handle(SetLotQualityCommand request, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse(request.Status, true, out InventoryLotStatus status))
        {
            return Result.Failure<InventoryLotResponse>(InventoryLotErrors.InvalidStatus);
        }

        string fingerprint = IdempotencyFingerprint.Compute(request.LotId, status.ToString(), request.Reason);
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

        InventoryLot? lot = await lots.GetAsync(request.LotId, cancellationToken);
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

        lots.SetOriginalRowVersion(lot, version.Value);
        DateTime now = clock.UtcNow;
        Result quality = lot.SetQualityState(status, request.Reason, request.ActorUserId, now);
        if (quality.IsFailure)
        {
            return Result.Failure<InventoryLotResponse>(quality.Error);
        }

        Result<InventoryOperation> claim = InventoryOperation.Create(
            "lot_quality",
            request.IdempotencyKey,
            fingerprint,
            request.LotId,
            now);

        if (claim.IsFailure)
        {
            return Result.Failure<InventoryLotResponse>(claim.Error);
        }

        operations.Insert(claim.Value);
        Result save = await unitOfWork.SaveAsync(
            InventoryErrors.ConcurrencyConflict,
            InventoryErrors.IdempotencyConflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<InventoryLotResponse>(save.Error)
            : await InventoryLotMapping.MapAsync(lot, warehouses, catalog, cancellationToken);
    }
}
