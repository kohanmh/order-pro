using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Application.Lots.Queries.GetLots;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Lots.Commands.CreateLot;

internal sealed class CreateLotCommandHandler(
    IWarehouseCommandRepository warehouses,
    IInventoryLotCommandRepository lots,
    IBusinessIdempotencyStore<InventoryWriteModule> operations,
    ICatalogProductDirectoryApi catalog,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateLotCommand, InventoryLotResponse>
{
    public async Task<Result<InventoryLotResponse>> Handle(CreateLotCommand request, CancellationToken cancellationToken)
    {
        VersionedBusinessFingerprint fingerprint = BusinessIdempotencyFingerprint.UpgradeDelimitedV1(true,
            request.ProductId,
            request.WarehouseId,
            request.LotNumber.Trim().ToUpperInvariant(),
            request.ManufacturedAt,
            request.ExpiresAt,
            request.OpeningQuantity,
            request.UnitCost,
            request.SupplierReference);

        Result<InventoryLot> result = await unitOfWork.ExecuteSerializableAsync<InventoryLot>(async ct =>
        {
            IdempotencyDecision replay = await InventoryOperationGuard.ReserveAsync(
                operations,
                "create_lot",
                request.IdempotencyKey,
                fingerprint,
                ct);

            if (replay.Error is not null)
            {
                return Result.Failure<InventoryLot>(replay.Error);
            }

            if (replay.ShouldReplay)
            {
                InventoryLot? existing = await lots.GetByIdAsync(replay.ResourceId, ct);
                return existing is null ? Result.Failure<InventoryLot>(InventoryLotErrors.NotFound(replay.ResourceId)) : Result.Success(existing);
            }

            Warehouse? warehouse = await warehouses.GetByIdAsync(request.WarehouseId, ct);
            if (warehouse is null || !warehouse.IsActive)
            {
                return Result.Failure<InventoryLot>(WarehouseErrors.NotFound(request.WarehouseId));
            }

            DateTime now = clock.UtcNow;
            Result<InventoryLot> create = InventoryLot.Create(
                request.ProductId,
                request.WarehouseId,
                request.LotNumber,
                request.ManufacturedAt,
                request.ExpiresAt,
                request.OpeningQuantity,
                request.UnitCost,
                request.SupplierReference,
                now);

            if (create.IsFailure)
            {
                return Result.Failure<InventoryLot>(create.Error);
            }

            Result claim = InventoryOperationGuard.Complete(operations, replay, create.Value.Id, now);

            if (claim.IsFailure)
            {
                return Result.Failure<InventoryLot>(claim.Error);
            }

            lots.Add(create.Value);
            return create;
        }, InventoryErrors.ConcurrencyConflict, InventoryErrors.IdempotencyConflict, cancellationToken);
        return result.IsFailure ? Result.Failure<InventoryLotResponse>(result.Error) : await InventoryLotMapping.MapAsync(result.Value, warehouses, catalog, cancellationToken);
    }
}
