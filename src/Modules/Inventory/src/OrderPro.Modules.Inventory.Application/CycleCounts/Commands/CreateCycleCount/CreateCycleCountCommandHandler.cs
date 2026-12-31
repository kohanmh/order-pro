using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.CycleCounts.Commands.CreateCycleCount;

internal sealed class CreateCycleCountCommandHandler(
    IWarehouseCommandRepository warehouses,
    ICycleCountCommandRepository counts,
    IBusinessIdempotency<InventoryWriteModule> operations,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateCycleCountCommand, CycleCountResponse>
{
    public async Task<Result<CycleCountResponse>> Handle(
        CreateCycleCountCommand request,
        CancellationToken cancellationToken)
    {
        if (request.Lines.Count is 0 or > 1000)
        {
            return Result.Failure<CycleCountResponse>(InventoryDocumentErrors.InvalidLineCount);
        }

        Result<IdempotencyExecution<InventoryWriteModule, Result<Guid>>> operation = InventoryOperations.CreateCycleCount(request);
        if (operation.IsFailure)
        {
            return Result.Failure<CycleCountResponse>(operation.Error);
        }

        bool replayed = false;

        async Task<Result<CycleCount>> StageAsync(IIdempotencyReservationScope<InventoryWriteModule> scope, CancellationToken ct)
        {
            if (!await warehouses.IsActiveAsync(request.WarehouseId, ct))
            {
                return Result.Failure<CycleCount>(WarehouseErrors.NotFound(request.WarehouseId));
            }

            Result<CycleCount> create = CycleCount.Create(
                request.CountNumber, request.WarehouseId, request.CountedAtUtc, request.ActorUserId);
            if (create.IsFailure)
            {
                return Result.Failure<CycleCount>(create.Error);
            }

            foreach (CycleCountLineRequest line in request.Lines)
            {
                Result added = create.Value.AddLine(line.LotId, line.CountedQuantity, line.Reason);
                if (added.IsFailure)
                {
                    return Result.Failure<CycleCount>(added.Error);
                }
            }

            counts.Add(create.Value);

            scope.SetCompletionTime(clock.UtcNow);
            return create;
        }

        async Task<Result<CycleCount>> ReplayAsync(Guid resourceId, CancellationToken ct)
        {
            replayed = true;
            CycleCount? existing = await counts.GetWithLinesAsync(resourceId, ct);
            return existing is null ? Result.Failure<CycleCount>(InventoryDocumentErrors.CycleCountNotFound(resourceId)) : Result.Success(existing);
        }

        Result<CycleCount> result = await unitOfWork.ExecuteSerializableAsync(
            ct => InventoryResourceReplay.ResolveAsync(operations, operation.Value, StageAsync, entity => entity.Id, ReplayAsync, ct),
            InventoryErrors.ConcurrencyConflict, InventoryErrors.IdempotencyConflict, cancellationToken);
        if (result.IsFailure)
        {
            return Result.Failure<CycleCountResponse>(result.Error);
        }
        return CycleCountMapping.Map(result.Value, replayed ? result.Value.Lines.Count : request.Lines.Count, replayed);
    }
}
