using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.Promotions;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Engagement.Application.Promotions.Commands.ArchivePromotion;

internal sealed class ArchivePromotionCommandHandler(
    IPromotionCommandRepository promotionRepository,
    IBusinessIdempotency<EngagementWriteModule> idempotency,
    IEngagementMutationCommitter mutationCommitter,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<ArchivePromotionCommand>
{
    public async Task<Result> Handle(ArchivePromotionCommand request, CancellationToken cancellationToken)
    {
        string fingerprint = IdempotencyFingerprint.Compute("promotions", request.Id);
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

        Promotion? promotion = await promotionRepository.GetByIdAsync(request.Id, cancellationToken);
        if (promotion is null)
        {
            return Result.Failure(PromotionErrors.NotFound(request.Id));
        }

        promotionRepository.SetOriginalRowVersion(promotion, rowVersion.Value);
        promotion.Archive();
        EngagementMutationCommit committed = await mutationCommitter.CommitAsync(operation, promotion.Id, dateTimeProvider.UtcNow,
            PromotionErrors.ConcurrencyConflict, PromotionErrors.CodeAlreadyExists, cancellationToken);
        return committed.Result.IsSuccess ? Result.Success() : Result.Failure(committed.Result.Error);
    }
}
