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
    IBusinessIdempotency<InventoryWriteModule> operations,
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

        Result<IdempotencyExecution<InventoryWriteModule, Result<Guid>>> operation = InventoryOperations.SetLotQuality(request, status);
        if (operation.IsFailure)
        {
            return Result.Failure<InventoryLotResponse>(operation.Error);
        }
        IdempotencyInspection<Result<Guid>> replay = await operations.InspectAsync(operation.Value, cancellationToken);
        if (replay.HasResult && replay.Result.IsFailure)
        {
            return Result.Failure<InventoryLotResponse>(replay.Result.Error);
        }

        InventoryLot? lot = await lots.GetByIdAsync(request.LotId, cancellationToken);
        if (lot is null)
        {
            return Result.Failure<InventoryLotResponse>(InventoryLotErrors.NotFound(request.LotId));
        }

        if (replay.HasResult)
        {
            return await InventoryLotMapping.MapAsync(lot, warehouses, catalog, cancellationToken);
        }

        Result<byte[]> version = RowVersionParser.Parse(request.RowVersion);
        if (version.IsFailure)
        {
            return Result.Failure<InventoryLotResponse>(version.Error);
        }

        return await unitOfWork.ExecuteSerializableAsync(
            ct => InventoryResourceReplay.ResolveAsync(operations, operation.Value, StageAsync, response => response.Id, ReplayAsync, ct),
            InventoryErrors.ConcurrencyConflict, InventoryErrors.IdempotencyConflict, cancellationToken);

        async Task<Result<InventoryLotResponse>> StageAsync(IIdempotencyReservationScope<InventoryWriteModule> scope, CancellationToken ct)
        {
            InventoryLot? locked = await lots.GetByIdAsync(request.LotId, ct);
            if (locked is null)
            {
                return Result.Failure<InventoryLotResponse>(InventoryLotErrors.NotFound(request.LotId));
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

            scope.SetCompletionTime(now);
            return await InventoryLotMapping.MapAsync(locked, warehouses, catalog, ct);
        }

        async Task<Result<InventoryLotResponse>> ReplayAsync(Guid _, CancellationToken ct)
        {
            InventoryLot? current = await lots.GetByIdAsync(request.LotId, ct);
            return current is null
                ? Result.Failure<InventoryLotResponse>(InventoryLotErrors.NotFound(request.LotId))
                : Result.Success(await InventoryLotMapping.MapAsync(current, warehouses, catalog, ct));
        }
    }

    private static string MovementType(InventoryLotStatus status) => status switch
    {
        InventoryLotStatus.Active => "release",
        InventoryLotStatus.Expired => "damage",
        _ => "lot_quality"
    };
}
