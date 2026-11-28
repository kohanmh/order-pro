using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Promotions;
using OrderPro.Modules.Engagement.Domain.PushCampaigns.CampaignMutationReceipts;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Engagement.Application.Promotions.Commands.CreatePromotion;

internal sealed class CreatePromotionCommandHandler(
    IPromotionRepository promotionRepository,
    ICampaignMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<CreatePromotionCommand, Guid>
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

        IdempotencyDecision replay = await IdempotencyGuard.EvaluateAsync(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);
        if (replay.Error is not null)
        {
            return Result.Failure<Guid>(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            return replay.ResourceId;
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

        Result receipt = MutationReceiptWriter.Insert(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            promotion.Id,
            "promotion-create",
            dateTimeProvider.UtcNow);
        if (receipt.IsFailure)
        {
            return Result.Failure<Guid>(receipt.Error);
        }

        promotionRepository.Insert(promotion);
        Result saveResult = await unitOfWork.SaveAsync(
            PromotionErrors.ConcurrencyConflict,
            PromotionErrors.CodeAlreadyExists,
            cancellationToken);
        return saveResult.IsFailure ? Result.Failure<Guid>(saveResult.Error) : promotion.Id;
    }
}
