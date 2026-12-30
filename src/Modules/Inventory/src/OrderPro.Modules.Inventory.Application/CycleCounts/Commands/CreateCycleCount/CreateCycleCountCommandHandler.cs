using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.CycleCounts.Commands.CreateCycleCount;

internal sealed class CreateCycleCountCommandHandler(
    IWarehouseCommandRepository warehouses,
    ICycleCountCommandRepository counts,
    IBusinessIdempotencyStore<InventoryWriteModule> operations,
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

        VersionedBusinessFingerprint fingerprint = BusinessIdempotencyFingerprint.UpgradeDelimitedV1(true,
            [request.CountNumber, request.WarehouseId, request.CountedAtUtc,
                request.Lines.OrderBy(x => x.LotId)
                    .Select(x => new object?[] { x.LotId, x.CountedQuantity, x.Reason }).ToArray()],
            ["v1", request.CountNumber, request.WarehouseId, request.CountedAtUtc,
                string.Join(';', request.Lines.OrderBy(x => x.LotId)
                    .Select(x => $"{x.LotId:N}:{x.CountedQuantity}:{x.Reason}"))]);

        bool replayed = false;
        Result<CycleCount> result = await unitOfWork.ExecuteSerializableAsync<CycleCount>(async ct =>
        {
            IdempotencyDecision replay = await InventoryOperationGuard.ReserveAsync(
                operations, "create_count", request.IdempotencyKey, fingerprint, ct);
            if (replay.Error is not null)
            {
                return Result.Failure<CycleCount>(replay.Error);
            }

            if (replay.ShouldReplay)
            {
                replayed = true;
                CycleCount? existing = await counts.GetWithLinesAsync(replay.ResourceId, ct);
                return existing is null ? Result.Failure<CycleCount>(InventoryDocumentErrors.CycleCountNotFound(replay.ResourceId)) : Result.Success(existing);
            }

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

            Result claim = InventoryOperationGuard.Complete(operations, replay, create.Value.Id, clock.UtcNow);
            if (claim.IsFailure)
            {
                return Result.Failure<CycleCount>(claim.Error);
            }
            return create;
        }, InventoryErrors.ConcurrencyConflict, InventoryErrors.IdempotencyConflict, cancellationToken);
        if (result.IsFailure)
        {
            return Result.Failure<CycleCountResponse>(result.Error);
        }
        return CycleCountMapping.Map(result.Value, replayed ? result.Value.Lines.Count : request.Lines.Count, replayed);
    }
}
