using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Domain;
using OrderPro.Modules.Inventory.Domain.Documents;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.CycleCounts;

internal sealed class CreateCycleCountCommandHandler(
    IWarehouseRepository warehouses,
    ICycleCountRepository counts,
    IInventoryOperationRepository operations,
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

        string fingerprint = IdempotencyFingerprint.Canonical(
            request.CountNumber,
            request.WarehouseId,
            request.CountedAtUtc,
            string.Join(
                ';',
                request.Lines
                    .OrderBy(x => x.LotId)
                    .Select(x => $"{x.LotId:N}:{x.CountedQuantity}:{x.Reason}")));

        IdempotencyDecision replay = await InventoryOperationGuard.EvaluateAsync(
            operations, "create_count", request.IdempotencyKey, fingerprint, cancellationToken);
        if (replay.Error is not null)
        {
            return Result.Failure<CycleCountResponse>(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            CycleCount? existing = await counts.GetWithLinesAsync(replay.ResourceId, cancellationToken);
            return existing is null
                ? Result.Failure<CycleCountResponse>(InventoryDocumentErrors.CycleCountNotFound(replay.ResourceId))
                : GetCycleCountsQueryHandler.Map(existing, existing.Lines.Count, true);
        }

        if (!await warehouses.IsActiveAsync(request.WarehouseId, cancellationToken))
        {
            return Result.Failure<CycleCountResponse>(WarehouseErrors.NotFound(request.WarehouseId));
        }

        Result<CycleCount> create = CycleCount.Create(
            request.CountNumber, request.WarehouseId, request.CountedAtUtc, request.ActorUserId);
        if (create.IsFailure)
        {
            return Result.Failure<CycleCountResponse>(create.Error);
        }

        counts.Insert(create.Value);
        foreach (CycleCountLineRequest line in request.Lines)
        {
            Result<CycleCountLine> created = CycleCountLine.Create(
                create.Value.Id, line.LotId, line.CountedQuantity, line.Reason);
            if (created.IsFailure)
            {
                return Result.Failure<CycleCountResponse>(created.Error);
            }

            counts.InsertLine(created.Value);
        }

        Result<InventoryOperation> claim = InventoryOperation.Create(
            "create_count", request.IdempotencyKey, fingerprint, create.Value.Id, clock.UtcNow);
        if (claim.IsFailure)
        {
            return Result.Failure<CycleCountResponse>(claim.Error);
        }

        operations.Insert(claim.Value);
        Result save = await unitOfWork.SaveAsync(
            InventoryErrors.ConcurrencyConflict, InventoryErrors.IdempotencyConflict, cancellationToken);
        return save.IsFailure
            ? Result.Failure<CycleCountResponse>(save.Error)
            : GetCycleCountsQueryHandler.Map(create.Value, request.Lines.Count, false);
    }
}
