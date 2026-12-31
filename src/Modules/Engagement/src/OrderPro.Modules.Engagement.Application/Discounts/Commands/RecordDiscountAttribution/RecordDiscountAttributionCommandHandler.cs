using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.DiscountUsages;
using OrderPro.Modules.Engagement.Domain.DiscountUsages.OrderItemDiscounts;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;
using OrderPro.Modules.Engagement.Application.Abstractions.Ordering;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.RecordDiscountAttribution;

internal sealed class RecordDiscountAttributionCommandHandler(
    IDiscountUsageCommandRepository usageRepository,
    IBusinessIdempotency<EngagementWriteModule> idempotency,
    IEngagementMutationCommitter mutationCommitter,
    IOrderingClient orderingClient,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<RecordDiscountAttributionCommand, DiscountAttributionResponse>
{
    public async Task<Result<DiscountAttributionResponse>> Handle(
        RecordDiscountAttributionCommand request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<DiscountAllocationLineInput> lines = request.Lines ?? [];
        if (lines.Count is 0 or > 500
            || lines.Any(x => x.Amount < 0 || x.OrderItemId == Guid.Empty)
            || lines.Select(x => x.OrderItemId).Distinct().Count() != lines.Count)
        {
            return Result.Failure<DiscountAttributionResponse>(DiscountErrors.InvalidAllocation);
        }

        string fingerprint = IdempotencyFingerprint.Compute(
            request.DiscountUsageId,
            string.Join(',', lines.OrderBy(x => x.OrderItemId).Select(x => $"{x.OrderItemId:N}:{x.Amount}")));
        IdempotencyExecution<EngagementWriteModule, Result<Guid>> operation =
            EngagementIdempotencyOperations.Mutation(request.IdempotencyKey, fingerprint);
        IdempotencyInspection<Result<Guid>> replay = await idempotency.InspectAsync(operation, cancellationToken);
        if (replay.HasResult && replay.Result.IsFailure)
        {
            return Result.Failure<DiscountAttributionResponse>(replay.Result.Error);
        }

        if (replay.HasResult)
        {
            return await ReplayAsync(request.DiscountUsageId, cancellationToken);
        }

        DiscountUsage? usage = await usageRepository.GetByIdAsync(request.DiscountUsageId, cancellationToken);
        if (usage is null)
        {
            return Result.Failure<DiscountAttributionResponse>(DiscountErrors.UsageNotFound(request.DiscountUsageId));
        }

        IReadOnlyList<OrderItemDiscount> existing =
            await usageRepository.GetLinesByUsageIdAsync(usage.Id, cancellationToken);
        if (existing.Count > 0)
        {
            decimal oldTotal = existing.Sum(x => x.Amount);
            return oldTotal == usage.Amount
                ? new DiscountAttributionResponse(usage.Id, usage.Amount, oldTotal, existing.Count, true)
                : Result.Failure<DiscountAttributionResponse>(DiscountErrors.AllocationConflict);
        }

        Result ownership = await orderingClient.EnsureOrderItemsBelongToOrderAsync(
            usage.OrderId,
            lines.Select(x => x.OrderItemId).ToArray(),
            request.AccessToken,
            cancellationToken);
        if (ownership.IsFailure)
        {
            return Result.Failure<DiscountAttributionResponse>(ownership.Error);
        }

        decimal total = lines.Sum(x => x.Amount);
        if (total != usage.Amount)
        {
            return Result.Failure<DiscountAttributionResponse>(DiscountErrors.AllocationDoesNotReconcile);
        }

        DateTime now = dateTimeProvider.UtcNow;
        foreach (DiscountAllocationLineInput line in lines)
        {
            Result<OrderItemDiscount> allocated;
            if (usage.PromotionId.HasValue)
            {
                allocated = OrderItemDiscount.Allocate(
                    line.OrderItemId,
                    usage.OrderId,
                    usage.PromotionId.Value,
                    usage.Id,
                    line.Amount,
                    now);
            }
            else
            {
                if (!usage.DiscountId.HasValue)
                {
                    return Result.Failure<DiscountAttributionResponse>(DiscountErrors.UsageSourceMissing);
                }

                allocated = OrderItemDiscount.AllocateDiscount(
                    line.OrderItemId,
                    usage.OrderId,
                    usage.DiscountId.Value,
                    usage.Id,
                    decimal.ToInt64(line.Amount),
                    now);
            }

            if (allocated.IsFailure)
            {
                return Result.Failure<DiscountAttributionResponse>(allocated.Error);
            }

            usageRepository.Add(allocated.Value);
        }

        EngagementMutationCommit committed = await mutationCommitter.CommitAsync(operation, usage.Id, now,
            DiscountErrors.ConcurrencyConflict, DiscountErrors.AllocationConflict, cancellationToken);
        if (committed.Result.IsFailure)
        {
            return Result.Failure<DiscountAttributionResponse>(committed.Result.Error);
        }

        return committed.Applied
            ? new DiscountAttributionResponse(usage.Id, usage.Amount, total, lines.Count, false)
            : await ReplayAsync(request.DiscountUsageId, cancellationToken);
    }
    private async Task<Result<DiscountAttributionResponse>> ReplayAsync(Guid usageId, CancellationToken cancellationToken)
    {
        DiscountUsage? replayedUsage = await usageRepository.GetByIdAsync(usageId, cancellationToken);
        if (replayedUsage is null)
        {
            return Result.Failure<DiscountAttributionResponse>(DiscountErrors.UsageNotFound(usageId));
        }

        IReadOnlyList<OrderItemDiscount> replayedLines =
            await usageRepository.GetLinesByUsageIdAsync(replayedUsage.Id, cancellationToken);
        return new DiscountAttributionResponse(
            replayedUsage.Id,
            replayedUsage.Amount,
            replayedLines.Sum(x => x.Amount),
            replayedLines.Count,
            true);
    }
}
