using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Promotions;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Engagement.Application.Promotions.Commands.UpdatePromotion;

internal sealed class UpdatePromotionCommandHandler(
    IPromotionCommandRepository promotionRepository,
    IBusinessIdempotency<EngagementWriteModule> idempotency,
    IEngagementMutationCommitter mutationCommitter,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<UpdatePromotionCommand>
{
    public async Task<Result> Handle(UpdatePromotionCommand request, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse(request.ValueKind, true, out PromotionValueKind kind))
        {
            return Result.Failure(PromotionErrors.InvalidConfiguration);
        }

        string fingerprint = IdempotencyFingerprint.Compute(
            request.Id,
            request.Code,
            kind,
            request.Value,
            request.MinimumAmount,
            request.UsageLimit,
            request.Budget,
            request.StartsAtUtc,
            request.EndsAtUtc,
            request.IsActive,
            request.RowVersion);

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

        Result configured = promotion.Configure(
            request.Code,
            kind,
            request.Value,
            request.MinimumAmount,
            request.UsageLimit,
            request.Budget,
            request.StartsAtUtc,
            request.EndsAtUtc,
            request.IsActive);
        if (configured.IsFailure)
        {
            return configured;
        }

        if (await promotionRepository.IsCodeTakenAsync(promotion.Code, promotion.Id, cancellationToken))
        {
            return Result.Failure(PromotionErrors.CodeAlreadyExists);
        }

        promotionRepository.SetOriginalRowVersion(promotion, rowVersion.Value);
        EngagementMutationCommit committed = await mutationCommitter.CommitAsync(operation, promotion.Id, dateTimeProvider.UtcNow,
            PromotionErrors.ConcurrencyConflict, PromotionErrors.CodeAlreadyExists, cancellationToken);
        return committed.Result.IsSuccess ? Result.Success() : Result.Failure(committed.Result.Error);
    }
}
