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
    IBusinessIdempotency<InventoryWriteModule> operations,
    ICatalogProductDirectoryApi catalog,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateLotCommand, InventoryLotResponse>
{
    public async Task<Result<InventoryLotResponse>> Handle(CreateLotCommand request, CancellationToken cancellationToken)
    {
        Result<IdempotencyExecution<InventoryWriteModule, Result<Guid>>> operation = InventoryOperations.CreateLot(request);
        if (operation.IsFailure)
        {
            return Result.Failure<InventoryLotResponse>(operation.Error);
        }

        async Task<Result<InventoryLot>> StageAsync(IIdempotencyReservationScope<InventoryWriteModule> scope, CancellationToken ct)
        {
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

            scope.SetCompletionTime(now);

            lots.Add(create.Value);
            return create;
        }

        async Task<Result<InventoryLot>> ReplayAsync(Guid resourceId, CancellationToken ct)
        {
            InventoryLot? existing = await lots.GetByIdAsync(resourceId, ct);
            return existing is null ? Result.Failure<InventoryLot>(InventoryLotErrors.NotFound(resourceId)) : Result.Success(existing);
        }

        Result<InventoryLot> result = await unitOfWork.ExecuteSerializableAsync(
            ct => InventoryResourceReplay.ResolveAsync(operations, operation.Value, StageAsync, entity => entity.Id, ReplayAsync, ct),
            InventoryErrors.ConcurrencyConflict, InventoryErrors.IdempotencyConflict, cancellationToken);
        return result.IsFailure ? Result.Failure<InventoryLotResponse>(result.Error) : await InventoryLotMapping.MapAsync(result.Value, warehouses, catalog, cancellationToken);
    }
}
