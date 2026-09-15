using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.RecordDiscountAttribution;

internal sealed class RecordDiscountAttributionCommandHandler(
    IDiscountUsageRepository usageRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<RecordDiscountAttributionCommand, DiscountAttributionResponse>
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

        DiscountUsage? usage = await usageRepository.GetAsync(request.DiscountUsageId, cancellationToken);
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

            usageRepository.Insert(allocated.Value);
        }

        Result saveResult = await unitOfWork.SaveAsync(
            DiscountErrors.ConcurrencyConflict,
            DiscountErrors.AllocationConflict,
            cancellationToken);
        return saveResult.IsFailure
            ? Result.Failure<DiscountAttributionResponse>(saveResult.Error)
            : new DiscountAttributionResponse(usage.Id, usage.Amount, total, lines.Count, false);
    }
}
