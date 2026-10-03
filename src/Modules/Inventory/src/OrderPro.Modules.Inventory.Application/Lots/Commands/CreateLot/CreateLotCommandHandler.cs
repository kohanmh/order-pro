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

namespace OrderPro.Modules.Inventory.Application.Lots.Commands.CreateLot;

internal sealed class CreateLotCommandHandler(
    IWarehouseRepository warehouses,
    IInventoryLotRepository lots,
    IInventoryOperationRepository operations,
    ICatalogClient catalog,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateLotCommand, InventoryLotResponse>
{
    public async Task<Result<InventoryLotResponse>> Handle(CreateLotCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute(
            request.ProductId,
            request.WarehouseId,
            request.LotNumber.Trim().ToUpperInvariant(),
            request.ManufacturedAt,
            request.ExpiresAt,
            request.OpeningQuantity,
            request.UnitCost,
            request.SupplierReference);

        IdempotencyDecision replay = await InventoryOperationGuard.EvaluateAsync(
            operations,
            "create_lot",
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);

        if (replay.Error is not null)
        {
            return Result.Failure<InventoryLotResponse>(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            InventoryLot? existing = await lots.GetAsync(replay.ResourceId, cancellationToken);
            return existing is null
                ? Result.Failure<InventoryLotResponse>(InventoryLotErrors.NotFound(replay.ResourceId))
                : await InventoryLotMapping.MapAsync(existing, warehouses, catalog, cancellationToken);
        }

        Warehouse? warehouse = await warehouses.GetAsync(request.WarehouseId, cancellationToken);
        if (warehouse is null || !warehouse.IsActive)
        {
            return Result.Failure<InventoryLotResponse>(WarehouseErrors.NotFound(request.WarehouseId));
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
            return Result.Failure<InventoryLotResponse>(create.Error);
        }

        Result<InventoryOperation> claim = InventoryOperation.Create(
            "create_lot",
            request.IdempotencyKey,
            fingerprint,
            create.Value.Id,
            now);

        if (claim.IsFailure)
        {
            return Result.Failure<InventoryLotResponse>(claim.Error);
        }

        lots.Insert(create.Value);
        operations.Insert(claim.Value);
        Result save = await unitOfWork.SaveAsync(
            InventoryErrors.ConcurrencyConflict,
            InventoryErrors.IdempotencyConflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<InventoryLotResponse>(save.Error)
            : await InventoryLotMapping.MapAsync(create.Value, warehouses, catalog, cancellationToken);
    }
}
