using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.ArchiveDiscount;

internal sealed class ArchiveDiscountCommandHandler(
    IDiscountCommandRepository discountRepository,
    IBusinessIdempotency<EngagementWriteModule> idempotency,
    IEngagementMutationCommitter mutationCommitter,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<ArchiveDiscountCommand>
{
    public async Task<Result> Handle(ArchiveDiscountCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute("discounts", request.Id);
        IdempotencyExecution<EngagementWriteModule, Result<Guid>> operation =
            EngagementIdempotencyOperations.Mutation(request.IdempotencyKey, fingerprint);
        IdempotencyInspection<Result<Guid>> replay = await idempotency.InspectAsync(operation, cancellationToken);
        if (replay.HasResult)
        {
            return replay.Result.IsSuccess ? Result.Success() : Result.Failure(replay.Result.Error);
        }

        Result<byte[]> rowVersion = RowVersionParser.Parse(request.RowVersion, EngagementErrors.InvalidRowVersion);
        if (rowVersion.IsFailure)
        {
            return Result.Failure(rowVersion.Error);
        }

        Discount? discount = await discountRepository.GetByIdAsync(request.Id, cancellationToken);
        if (discount is null)
        {
            return Result.Failure(DiscountErrors.NotFound(request.Id));
        }

        discountRepository.SetOriginalRowVersion(discount, rowVersion.Value);
        Result archived = discount.SetActive(false);
        if (archived.IsFailure)
        {
            return archived;
        }
        EngagementMutationCommit committed = await mutationCommitter.CommitAsync(operation, discount.Id, dateTimeProvider.UtcNow,
            DiscountErrors.ConcurrencyConflict, DiscountErrors.CodeAlreadyExists, cancellationToken);
        if (committed.Applied)
        {
            DiscountAudienceCache.Invalidate();
        }

        return committed.Result.IsSuccess ? Result.Success() : Result.Failure(committed.Result.Error);
    }
}
