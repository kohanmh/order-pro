using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Promotions;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Engagement.Application.Promotions.Commands.CreatePromotion;

internal sealed class CreatePromotionCommandHandler(
    IPromotionCommandRepository promotionRepository,
    IBusinessIdempotency<EngagementWriteModule> idempotency,
    IEngagementMutationCommitter mutationCommitter,
    IDateTimeProvider dateTimeProvider) : ICommandHandler<CreatePromotionCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreatePromotionCommand request, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse(request.ValueKind, true, out PromotionValueKind kind))
        {
            return Result.Failure<Guid>(PromotionErrors.InvalidConfiguration);
        }

        string fingerprint = IdempotencyFingerprint.Compute(
            request.Code,
            kind,
            request.Value,
            request.MinimumAmount,
            request.UsageLimit,
            request.Budget,
            request.StartsAtUtc,
            request.EndsAtUtc,
            request.IsActive);

        IdempotencyExecution<EngagementWriteModule, Result<Guid>> operation =
            EngagementIdempotencyOperations.Mutation(request.IdempotencyKey, fingerprint);
        IdempotencyInspection<Result<Guid>> replay = await idempotency.InspectAsync(operation, cancellationToken);
        if (replay.HasResult)
        {
            return replay.Result;
        }

        Result<Promotion> created = Promotion.Create(
            request.Code,
            kind,
            request.Value,
            request.MinimumAmount,
            request.UsageLimit,
            request.Budget,
            request.StartsAtUtc,
            request.EndsAtUtc);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        Promotion promotion = created.Value;
        if (!request.IsActive)
        {
            promotion.Archive();
        }

        if (await promotionRepository.IsCodeTakenAsync(promotion.Code, null, cancellationToken))
        {
            return Result.Failure<Guid>(PromotionErrors.CodeAlreadyExists);
        }

        promotionRepository.Add(promotion);
        EngagementMutationCommit committed = await mutationCommitter.CommitAsync(operation, promotion.Id, dateTimeProvider.UtcNow,
            PromotionErrors.ConcurrencyConflict, PromotionErrors.CodeAlreadyExists, cancellationToken);
        return committed.Result;
    }
}
