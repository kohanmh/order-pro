using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.CycleCounts.Commands.PostCycleCount;

internal sealed class PostCycleCountCommandHandler(
    ICycleCountCommandRepository counts,
    IInventoryLotCommandRepository lots,
    IStockCommandRepository stocks,
    IStockMovementCommandRepository movements,
    IBusinessIdempotency<InventoryWriteModule> operations,
    IDateTimeProvider clock,
    IWarehouseCommandRepository warehouses,
    IUnitOfWork unitOfWork) : ICommandHandler<PostCycleCountCommand, CycleCountResponse>
{
    public Task<Result<CycleCountResponse>> Handle(
        PostCycleCountCommand request,
        CancellationToken cancellationToken)
    {
        Result<IdempotencyExecution<InventoryWriteModule, Result<Guid>>> operation = InventoryOperations.PostCycleCount(request);
        if (operation.IsFailure)
        {
            return Task.FromResult(Result.Failure<CycleCountResponse>(operation.Error));
        }

        return unitOfWork.ExecuteSerializableAsync(
            ct => InventoryResourceReplay.ResolveAsync(operations, operation.Value, StageAsync, response => response.Id, ReplayAsync, ct),
            InventoryErrors.ConcurrencyConflict, InventoryErrors.IdempotencyConflict, cancellationToken);

        async Task<Result<CycleCountResponse>> StageAsync(IIdempotencyReservationScope<InventoryWriteModule> scope, CancellationToken ct)
        {
            CycleCount? doc = await counts.GetWithLinesAsync(request.CycleCountId, ct);
            if (doc is null)
            {
                return Result.Failure<CycleCountResponse>(InventoryDocumentErrors.CycleCountNotFound(request.CycleCountId));
            }

            Result<byte[]> version = RowVersionParser.Parse(request.RowVersion);
            if (version.IsFailure)
            {
                return Result.Failure<CycleCountResponse>(version.Error);
            }

            counts.SetOriginalRowVersion(doc, version.Value);
            Warehouse? warehouse = await warehouses.GetByIdAsync(doc.WarehouseId, ct);
            if (warehouse?.IsDistributorManaged == true)
            {
                return Result.Failure<CycleCountResponse>(StockErrors.DistributorManagedStock);
            }

            DateTime now = clock.UtcNow;
            foreach (CycleCountLine line in doc.Lines)
            {
                InventoryLot? lot = await lots.GetByIdAsync(line.LotId, ct);
                if (lot is null)
                {
                    return Result.Failure<CycleCountResponse>(InventoryLotErrors.NotFound(line.LotId));
                }

                if (lot.WarehouseId != doc.WarehouseId)
                {
                    return Result.Failure<CycleCountResponse>(InventoryDocumentErrors.CountLotWrongWarehouse);
                }

                decimal system = lot.Quantity;
                Result<decimal> variance = lot.Reconcile(line.CountedQuantity, now);
                if (variance.IsFailure)
                {
                    return Result.Failure<CycleCountResponse>(variance.Error);
                }

                Result postedLine = doc.PostLine(line.Id, system, line.Reason);
                if (postedLine.IsFailure)
                {
                    return Result.Failure<CycleCountResponse>(postedLine.Error);
                }

                Stock? stock = await stocks.GetByProductWarehouseAsync(lot.ProductId, doc.WarehouseId, ct);
                if (stock is null)
                {
                    return Result.Failure<CycleCountResponse>(StockErrors.StockNotFound);
                }

                if (variance.Value != 0)
                {
                    Result change = stock.ChangeOnHand(variance.Value, now);
                    if (change.IsFailure)
                    {
                        return Result.Failure<CycleCountResponse>(change.Error);
                    }

                    if (!lot.IsSellable(DateOnly.FromDateTime(now)))
                    {
                        Result quarantine = stock.ChangeQuarantine(variance.Value, now);
                        if (quarantine.IsFailure)
                        {
                            return Result.Failure<CycleCountResponse>(quarantine.Error);
                        }
                    }

                    Result<StockMovement> movement = StockMovement.Create(
                        stock,
                        Math.Abs(variance.Value),
                        "cycle_count_adjustment",
                        "cycle-count:" + request.CycleCountId + ":" + line.Id,
                        request.CycleCountId,
                        now);

                    if (movement.IsFailure)
                    {
                        return Result.Failure<CycleCountResponse>(movement.Error);
                    }

                    movements.Add(movement.Value);
                }
            }

            Result post = doc.Post(now);
            if (post.IsFailure)
            {
                return Result.Failure<CycleCountResponse>(post.Error);
            }

            scope.SetCompletionTime(now);

            return CycleCountMapping.Map(doc, doc.Lines.Count, false);
        }

        async Task<Result<CycleCountResponse>> ReplayAsync(Guid _, CancellationToken ct)
        {
            CycleCount? doc = await counts.GetWithLinesAsync(request.CycleCountId, ct);
            return doc is null
                ? Result.Failure<CycleCountResponse>(InventoryDocumentErrors.CycleCountNotFound(request.CycleCountId))
                : Result.Success(CycleCountMapping.Map(doc, doc.Lines.Count, true));
        }
    }
}
